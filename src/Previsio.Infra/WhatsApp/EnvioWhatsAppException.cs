namespace Previsio.Infra.WhatsApp;

/// <summary>
/// Falha ao mandar pelo WhatsApp, com uma frase que pode ir para a tela e para o registro de envios.
/// </summary>
public class EnvioWhatsAppException : Exception
{
    public EnvioWhatsAppException(string mensagem)
        : base(mensagem)
    {
    }
}
