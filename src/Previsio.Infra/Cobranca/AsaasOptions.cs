namespace Previsio.Infra.Cobranca;

/// <summary>
/// Seção "Asaas". As chaves vêm de variáveis de ambiente (Asaas__ApiKey, Asaas__WebhookToken), nunca do Git.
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
