using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Vencimentos;

namespace Previsio.Api.Jobs;

/// <summary>
/// De hora em hora: alerta de vencimentos por WhatsApp das redes cuja hora é agora. Job separado do
/// e-mail: se o provedor do WhatsApp falhar, o e-mail e a sincronização não ficam esperando.
/// </summary>
public class AlertaWhatsAppJob
{
    private readonly ExecutorPorRede _redes;

    public AlertaWhatsAppJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<AlertaWhatsAppService>("alerta-whatsapp", (s, c) => s.EnviarDevidosAsync(c), cancelamento);
    }
}
