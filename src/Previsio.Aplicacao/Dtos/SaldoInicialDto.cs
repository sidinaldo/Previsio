namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Saldo bancário da empresa numa data. Valor pode ser negativo; Data vazia = hoje.
/// </summary>
public class SaldoInicialDto
{
    public decimal? Valor { get; set; }
    public DateTime? Data { get; set; }
}
