namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Realizado × previsto de um mês (ou do período todo, com Mes nulo): saídas por categoria e as entradas.
/// </summary>
public class MesRealizadoPrevistoDto
{
    // Primeiro dia do mês; nulo no total do período
    public DateTime? Mes { get; set; }
    public List<LinhaRealizadoPrevistoDto> Saidas { get; set; } = new List<LinhaRealizadoPrevistoDto>();
    public LinhaRealizadoPrevistoDto TotalSaidas { get; set; } = new LinhaRealizadoPrevistoDto();
    // Nulo quando a rede não mostra contas a receber (fluxo de caixa desligado)
    public LinhaRealizadoPrevistoDto? Entradas { get; set; }
}
