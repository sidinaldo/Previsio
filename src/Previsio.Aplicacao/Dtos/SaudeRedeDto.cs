namespace Previsio.Aplicacao.Dtos;

public class SaudeRedeDto
{
    public int ClienteId { get; set; }
    public string Nome { get; set; } = "";
    // "Contratado", "EmTeste" ou "TesteEncerrado" e, no teste, os dias que faltam
    public string Contrato { get; set; } = "Contratado";
    public int? DiasRestantesTeste { get; set; }
    // Tem aviso aberto (os mesmos do sininho)
    public bool Atencao { get; set; }
    public int AvisosAbertos { get; set; }
    // Caixa LEGADA da rede, por IMAP; nula quando a rede não configurou
    public SaudeCaixaDto? Caixa { get; set; }
    // Endereço de encaminhamento da rede na caixa do Previsio; nulo com a caixa desligada
    public string? EnderecoNotas { get; set; }
    // Nulo quando a rede não usa WhatsApp (alerta e resumo desligados)
    public SaudeWhatsAppDto? WhatsApp { get; set; }
    public int NotasAguardando { get; set; }
    public int NotasComProblema { get; set; }
    public DateTime? UltimaNotaEm { get; set; }
    public List<SaudeEmpresaDto> Empresas { get; set; } = new List<SaudeEmpresaDto>();
}
