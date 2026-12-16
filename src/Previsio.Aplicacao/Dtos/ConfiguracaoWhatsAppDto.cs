namespace Previsio.Aplicacao.Dtos;

/// <summary>WhatsApp do Previsio pela Evolution API (seção WhatsApp), sem a chave.</summary>
public class ConfiguracaoWhatsAppDto : ConfiguracaoSecaoDto
{
    public string BaseUrl { get; set; } = "";
    public bool ApiKeyInformada { get; set; }
    public string Instancia { get; set; } = "";
}
