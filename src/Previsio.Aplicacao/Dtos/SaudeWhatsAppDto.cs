namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// WhatsApp da rede na tela Saúde: o último dia com envio, quantas mensagens saíram e quantas falharam.
/// </summary>
public class SaudeWhatsAppDto
{
    // Nulo quando ainda não houve envio nos últimos dias
    public DateTime? UltimoDia { get; set; }
    public int Enviados { get; set; }
    public int Falhas { get; set; }
    public DateTime? UltimaFalhaEm { get; set; }
    public string? UltimoErro { get; set; }
    // Nenhuma mensagem do último dia saiu: o número pode estar bloqueado ou desconectado
    public bool Falhando { get; set; }
}
