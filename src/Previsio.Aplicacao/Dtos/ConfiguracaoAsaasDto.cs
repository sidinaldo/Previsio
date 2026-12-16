namespace Previsio.Aplicacao.Dtos;

/// <summary>Cobrança pelo Asaas (seção Asaas), sem a chave da API nem o token do webhook.</summary>
public class ConfiguracaoAsaasDto : ConfiguracaoSecaoDto
{
    public string BaseUrl { get; set; } = "";
    public bool Producao { get; set; }
    public bool ApiKeyInformada { get; set; }
    public bool WebhookTokenInformado { get; set; }
    // Endereço para cadastrar no webhook do painel do Asaas (nulo sem Front:Url no servidor)
    public string? UrlWebhook { get; set; }
}
