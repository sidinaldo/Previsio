using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.LeituraEmail;

namespace Previsio.Api.Jobs;

/// <summary>
/// Job do Hangfire que lê as caixas de e-mail (a cada 10 minutos). A regra fica no LeituraEmailService.
/// </summary>
public class LeituraEmailJob
{
    private readonly ExecutorPorRede _redes;

    public LeituraEmailJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<LeituraEmailService>("leitura-email", (s, c) => s.LerTodasAsync(c), cancelamento);
    }
}
