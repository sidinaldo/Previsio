namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// O WhatsApp do próprio usuário para os alertas: o número e o consentimento (opt-in).
/// Telefone vazio apaga o número e tira o consentimento.
/// </summary>
public class MeuWhatsAppDto
{
    public string? Telefone { get; set; }
    public bool OptIn { get; set; }
    // Só leitura
    public DateTime? OptInEm { get; set; }
    // Administradores não recebem os alertas da rede (só o teste)
    public bool RecebeAlertasDaRede { get; set; }
}
