namespace Previsio.Aplicacao.Dtos;

public class SaudeEmpresaDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Cnpj { get; set; } = "";
    public bool ErpConectado { get; set; }
    // Validade do token de acesso; o Previsio renova sozinho antes de vencer
    public DateTime? TokenValidoAte { get; set; }
    public DateTime? UltimaSincronizacaoEm { get; set; }
    // Só para empresa com caixa de e-mail própria (LEGADO, por IMAP)
    public SaudeCaixaDto? Caixa { get; set; }
    // Busca completa na SEFAZ: certificado, UF, último NSU, última busca e situação
    public SaudeSefazDto Sefaz { get; set; } = new SaudeSefazDto();
    public int NotasAguardando { get; set; }
    public int NotasComProblema { get; set; }
    public int AvisosAbertos { get; set; }
}
