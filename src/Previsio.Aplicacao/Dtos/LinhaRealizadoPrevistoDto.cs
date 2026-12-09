namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Previsto × realizado de uma categoria (ou de "Recebimentos", ou do total) num mês ou no período.
/// Diferença = realizado − previsto; percentual = diferença ÷ previsto (nulo quando não havia previsto).
/// </summary>
public class LinhaRealizadoPrevistoDto
{
    public string Nome { get; set; } = "";
    public string Tipo { get; set; } = "";
    public decimal Previsto { get; set; }
    public decimal Realizado { get; set; }
    public decimal Diferenca { get; set; }
    public decimal? Percentual { get; set; }
    // Desvio acima do limite da rede (em módulo): a tela e a planilha destacam
    public bool Destaque { get; set; }
}
