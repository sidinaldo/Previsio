namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Uma linha do DRE (uma categoria, "Recebimentos" ou um total): o valor do período e de cada mês,
/// na mesma ordem de <see cref="DreDto.Meses"/>.
/// </summary>
public class LinhaDreDto
{
    public string Nome { get; set; } = "";
    // TotalCategoria.Tipo* ("categoria", "sem", "conferir", "naoidentificada"), "recebimentos" ou "total"
    public string Tipo { get; set; } = "";
    public decimal Total { get; set; }
    public int Quantidade { get; set; }
    public List<decimal> PorMes { get; set; } = new List<decimal>();
}
