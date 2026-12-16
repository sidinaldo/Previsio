namespace Previsio.Infra.Cobranca;

/// <summary>
/// Seção "Asaas". Vem da tela "Configurações do SaaS" (chaves protegidas no banco); enquanto ela nunca
/// foi salva, das variáveis de ambiente Asaas__BaseUrl, Asaas__ApiKey e Asaas__WebhookToken. Nunca do Git.
/// Sem ApiKey a cobrança fica desligada e as telas mostram isso.
/// </summary>
public class AsaasOptions
{
    public const string Secao = "Asaas";
    public const string UrlSandbox = "https://api-sandbox.asaas.com";

    // Produção: https://api.asaas.com
    public string BaseUrl { get; set; } = UrlSandbox;
    public string ApiKey { get; set; } = "";
    // O mesmo token cadastrado no webhook do painel do Asaas (vem no cabeçalho asaas-access-token)
    public string WebhookToken { get; set; } = "";
}
