namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// O que o cliente final do BPO recebe e quando. Os campos nulos seguem a configuração do BPO.
/// Vale para o e-mail e o WhatsApp que vão ao cliente; a equipe do BPO segue o horário do BPO.
/// </summary>
public class AlteracaoAlertasClienteFinalDto
{
    public bool WhatsAppAlertaAtivo { get; set; }
    public bool WhatsAppResumoAtivo { get; set; }
    public int? AlertaHora { get; set; }
    // 1, 3 ou 7
    public int? WhatsAppAntecedenciaDias { get; set; }
    // 0 (domingo) a 6, ou 7 = todo dia útil
    public int? ResumoDia { get; set; }
    public int? ResumoHora { get; set; }
    // Contas a receber no painel e nos relatórios deste cliente final
    public bool? MostrarFluxoCaixa { get; set; }
}

/// <summary>A configuração do cliente final e o que vale hoje no BPO, para a tela mostrar os dois.</summary>
public class AlertasClienteFinalDto : AlteracaoAlertasClienteFinalDto
{
    public int ClienteFinalId { get; set; }
    // "Bpo", "ClienteFinal" ou "Ambos": com "Bpo", nada vai ao cliente
    public string DestinoAlertas { get; set; } = "Bpo";

    public int BpoAlertaHora { get; set; }
    public int BpoWhatsAppAntecedenciaDias { get; set; }
    public int BpoResumoDia { get; set; }
    public int BpoResumoHora { get; set; }
    public bool BpoMostrarFluxoCaixa { get; set; }
    // O e-mail ao cliente depende de o BPO ter o alerta diário e o resumo ligados
    public bool BpoEmailAlertaAtivo { get; set; }
    public bool BpoEmailResumoAtivo { get; set; }

    public bool WhatsAppDisponivel { get; set; }
    // Usuários do cliente final com o número cadastrado e autorizado
    public int WhatsAppDestinatarios { get; set; }
}
