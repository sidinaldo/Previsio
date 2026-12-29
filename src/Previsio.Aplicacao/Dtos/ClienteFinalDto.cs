namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Cliente final de um BPO: nome, para quem vão os alertas e quantos CNPJs e usuários ele tem.
/// </summary>
public class ClienteFinalDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    // "Bpo", "ClienteFinal" ou "Ambos"
    public string DestinoAlertas { get; set; } = "Bpo";
    public bool Ativo { get; set; }
    // Empresas (CNPJs) ativas vinculadas
    public int QuantidadeEmpresas { get; set; }
    public int QuantidadeUsuarios { get; set; }
    // Pessoas ativas da equipe com este cliente final na carteira
    public List<string> Operadores { get; set; } = new List<string>();
    // O BPO usa carteiras e ninguém tem este cliente final (ativo) na sua
    public bool SemOperador { get; set; }
}
