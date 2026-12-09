using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.BuscaSefaz;

namespace Previsio.Api.Jobs;

/// <summary>
/// De 15 em 15 minutos: busca completa na SEFAZ das empresas cuja hora de buscar chegou
/// (cada empresa espera o intervalo de BuscaSefaz:IntervaloMinutos entre uma busca e outra).
/// </summary>
public class BuscaCompletaSefazJob
{
    private readonly ExecutorPorRede _redes;

    public BuscaCompletaSefazJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 1200)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<BuscaCompletaSefazService>("busca-completa-sefaz", (s, c) => s.ExecutarAsync(c), cancelamento);
    }
}
