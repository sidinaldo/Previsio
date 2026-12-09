namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Receitas − Despesas = Resultado de um recorte (a rede toda ou uma empresa).
/// Receitas vem vazia quando a rede não mostra contas a receber (fluxo de caixa desligado).
/// </summary>
public class BlocoDreDto
{
    public List<LinhaDreDto> Receitas { get; set; } = new List<LinhaDreDto>();
    public LinhaDreDto TotalReceitas { get; set; } = new LinhaDreDto();
    public List<LinhaDreDto> Despesas { get; set; } = new List<LinhaDreDto>();
    public LinhaDreDto TotalDespesas { get; set; } = new LinhaDreDto();
    public LinhaDreDto Resultado { get; set; } = new LinhaDreDto();
}
