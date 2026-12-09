using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Cobranca;

namespace Previsio.Api.Jobs;

/// <summary>
/// De hora em hora: bloqueio por cobrança (inadimplência além da tolerância, cancelamento com o período
/// pago encerrado) e desbloqueio de quem voltou a ficar em dia. Não apaga nada.
/// </summary>
public class CobrancaJob
{
    private readonly ExecutorPorRede _redes;

    public CobrancaJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<CobrancaService>("cobranca", (s, c) => s.ReavaliarAsync(null, c), cancelamento);
    }
}
