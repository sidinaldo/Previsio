namespace Previsio.Aplicacao.Dtos;

/// <summary>Busca completa na SEFAZ de uma empresa, para a tela Saúde.</summary>
public class SaudeSefazDto
{
    public bool BuscaAtiva { get; set; }
    // "Proprio", "Matriz" (certificado de outra empresa da rede com a mesma raiz de CNPJ) ou "Nenhum"
    public string Certificado { get; set; } = "Nenhum";
    public string? CertificadoDe { get; set; }
    public DateTime? CertificadoValidoAte { get; set; }
    public string? Uf { get; set; }
    // A primeira busca já aconteceu (ela pula o histórico e guarda o NSU mais novo)
    public bool Iniciada { get; set; }
    public string? UltimoNsu { get; set; }
    public DateTime? UltimaBuscaEm { get; set; }
    public DateTime? ProximaBuscaEm { get; set; }
    public string? Situacao { get; set; }
    // O que impede a busca agora (ProblemaSefaz) e a ação para corrigir; nulos quando está tudo certo
    public string? Problema { get; set; }
    public string? ProblemaMensagem { get; set; }
    public bool Falhando { get; set; }
}
