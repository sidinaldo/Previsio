namespace Previsio.Aplicacao.Dtos;

/// <summary>Plano de assinatura; limite nulo = sem limite.</summary>
public class PlanoDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public decimal PrecoMensal { get; set; }
    public int? LimiteCnpjs { get; set; }
    public int? LimiteUsuarios { get; set; }
    public int? LimiteClientesFinais { get; set; }
    public bool Ativo { get; set; }
    // Quantas redes usam o plano
    public int Redes { get; set; }
}
