namespace Previsio.Aplicacao.Dtos;

/// <summary>Quanto a rede usa de um limite do plano. Limite nulo = sem limite.</summary>
public class UsoPlanoDto
{
    public string Nome { get; set; } = "";
    public int Usados { get; set; }
    public int? Limite { get; set; }
    public bool AcimaDoLimite { get; set; }
    // Novos cadastros recusados: já chegou ao limite
    public bool NoLimite { get; set; }
}
