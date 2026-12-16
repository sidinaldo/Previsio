namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Asaas digitado na tela. Chave e token vazios mantêm os gravados (a chave, só no mesmo ambiente:
/// a de sandbox não serve na produção). Desligar = apaga a chave e o token (cobrança desligada).
/// </summary>
public class DadosAsaasDto
{
    public bool Producao { get; set; }
    public string? ApiKey { get; set; }
    public string? WebhookToken { get; set; }
    public bool Desligar { get; set; }
}
