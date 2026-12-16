namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Evolution API digitada na tela. Chave vazia mantém a gravada, se o endereço não mudou.
/// Desligar = apaga a chave (os alertas por WhatsApp param; o e-mail segue).
/// </summary>
public class DadosWhatsAppDto
{
    public string BaseUrl { get; set; } = "";
    public string? ApiKey { get; set; }
    public string Instancia { get; set; } = "";
    public bool Desligar { get; set; }
}
