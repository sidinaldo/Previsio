namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Realizado × previsto pelo regime de vencimento: previsto = tudo que vence no mês (em aberto, paga
/// e parcialmente paga; sem devolvida e cancelada); realizado = a parte já paga ou recebida.
/// A parcialmente paga fica só no previsto até ser quitada.
/// </summary>
public class RealizadoPrevistoDto
{
    public string RedeNome { get; set; } = "";
    public string? ClienteFinalNome { get; set; }
    public int? EmpresaId { get; set; }
    public DateTime GeradoEm { get; set; }
    public DateTime De { get; set; }
    public DateTime Ate { get; set; }
    // Desvio (em %) acima do qual a categoria fica em destaque; vem da rede (padrão 10)
    public int LimitePercentual { get; set; }
    public bool MostrarEntradas { get; set; }
    public List<MesRealizadoPrevistoDto> Meses { get; set; } = new List<MesRealizadoPrevistoDto>();
    public MesRealizadoPrevistoDto Periodo { get; set; } = new MesRealizadoPrevistoDto();
}
