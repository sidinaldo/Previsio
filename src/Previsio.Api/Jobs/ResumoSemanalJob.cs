using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Resumos;

namespace Previsio.Api.Jobs;

/// <summary>
/// Roda de hora em hora e envia o resumo semanal das redes cujo dia e hora chegaram.
/// </summary>
public class ResumoSemanalJob
{
    private readonly ExecutorPorRede _redes;

    public ResumoSemanalJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<ResumoSemanalService>("resumo-semanal", (s, c) => s.EnviarDevidosAsync(c), cancelamento);
    }
}
