using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Notas;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Api.Jobs;

/// <summary>
/// Job do Hangfire que lança as notas no Bling (a cada 10 minutos e ao receber uma nota).
/// A regra fica no LancamentoNotaService; cada rede roda no escopo dela.
/// </summary>
public class LancamentoNotaJob
{
    private readonly ExecutorPorRede _redes;
    private readonly IRepositorio<NotaFiscal> _notas;

    public LancamentoNotaJob(ExecutorPorRede redes, IRepositorio<NotaFiscal> notas)
    {
        _redes = redes;
        _notas = notas;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 0)]
    public Task LancarPendentesAsync(CancellationToken cancelamento)
    {
        return _redes.ParaCadaRedeAsync<LancamentoNotaService>("lancamento", (s, c) => s.LancarPendentesAsync(c), cancelamento);
    }

    /// <summary>Uma nota (recebida agora ou "tentar de novo"): no escopo da rede dona dela.</summary>
    public async Task<bool> LancarAsync(int notaId, CancellationToken cancelamento)
    {
        int? rede = await _redes.RedeDeAsync(_notas, n => n.Id == notaId, n => n.ClienteId, cancelamento);
        if (!rede.HasValue)
        {
            return true;
        }
        bool blingRespondeu = true;
        await _redes.NaRedeAsync<LancamentoNotaService>(rede.Value, async (s, c) =>
        {
            blingRespondeu = await s.LancarAsync(notaId, c);
        }, cancelamento);
        return blingRespondeu;
    }
}
