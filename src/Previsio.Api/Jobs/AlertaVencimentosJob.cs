using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Vencimentos;

namespace Previsio.Api.Jobs;

/// <summary>
/// De hora em hora: e-mail das contas que vencem hoje e amanhã, na hora escolhida por cada rede.
/// </summary>
public class AlertaVencimentosJob
{
    private readonly ExecutorPorRede _redes;

    public AlertaVencimentosJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<AlertaVencimentosService>("alerta-vencimentos", (s, c) => s.EnviarDevidosAsync(c), cancelamento);
    }
}
