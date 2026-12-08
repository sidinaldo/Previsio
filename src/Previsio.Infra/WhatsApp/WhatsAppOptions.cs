namespace Previsio.Infra.WhatsApp;

/// <summary>
/// Seção "WhatsApp": a Evolution API que já atende a Nexora na mesma VPS.
/// ⚠️ SÓ POR VARIÁVEL DE AMBIENTE (WhatsApp__BaseUrl, WhatsApp__ApiKey, WhatsApp__Instancia):
/// o token e o número remetente nunca vão para o appsettings versionado. Faltando qualquer um,
/// o WhatsApp fica desligado e o e-mail segue como sempre.
/// </summary>
public class WhatsAppOptions
{
    public const string Secao = "WhatsApp";

    // Ex.: http://evolution:8080 (pela rede interna, sem hostname público)
    public string BaseUrl { get; set; } = "";
    // Header "apikey" (AUTHENTICATION_API_KEY da Evolution)
    public string ApiKey { get; set; } = "";
    // Instância da Evolution conectada ao número remetente do Previsio
    public string Instancia { get; set; } = "";
    public int TimeoutSegundos { get; set; } = 30;

    public bool Completo
    {
        get
        {
            return !string.IsNullOrWhiteSpace(BaseUrl)
                && !string.IsNullOrWhiteSpace(ApiKey)
                && !string.IsNullOrWhiteSpace(Instancia);
        }
    }
}
