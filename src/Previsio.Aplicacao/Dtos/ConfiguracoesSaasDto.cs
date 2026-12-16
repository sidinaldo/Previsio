namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Tela "Configurações do SaaS" (só o admin da Soft.IO). Senhas e chaves nunca saem da API: só se há
/// uma gravada. Cada seção salva na tela passa a valer no lugar do appsettings e das variáveis de ambiente.
/// </summary>
public class ConfiguracoesSaasDto
{
    public ConfiguracaoSmtpDto Smtp { get; set; } = new ConfiguracaoSmtpDto();
    public ConfiguracaoAsaasDto Asaas { get; set; } = new ConfiguracaoAsaasDto();
    public ConfiguracaoCobrancaDto Cobranca { get; set; } = new ConfiguracaoCobrancaDto();
    public ConfiguracaoWhatsAppDto WhatsApp { get; set; } = new ConfiguracaoWhatsAppDto();
}
