using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Contratos;

namespace Previsio.Api.Jobs;

/// <summary>
/// De hora em hora: avisos por e-mail do fim do teste grátis.
/// </summary>
public class AvisosTesteJob
{
    private readonly ExecutorPorRede _redes;

    public AvisosTesteJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<AvisosTesteService>("avisos-teste", (s, c) => s.EnviarAsync(c), cancelamento);
    }
}
