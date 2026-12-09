using Hangfire;
using Previsio.Aplicacao.Vencimentos;

namespace Previsio.Api.Jobs;

/// <summary>
/// De hora em hora: alerta de vencimentos por WhatsApp das redes cuja hora é agora. Job separado do
/// e-mail: se o provedor do WhatsApp falhar, o e-mail e a sincronização não ficam esperando.
/// </summary>
public class AlertaWhatsAppJob
{
    private readonly AlertaWhatsAppService _alertas;

    public AlertaWhatsAppJob(AlertaWhatsAppService alertas)
    {
        _alertas = alertas;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        return _alertas.EnviarDevidosAsync(cancelamento);
    }
}
