namespace Previsio.Aplicacao.Dtos;

public class FaturaDto
{
    public int Id { get; set; }
    public decimal Valor { get; set; }
    public DateTime Vencimento { get; set; }
    // "Pendente", "Paga", "Vencida", "Cancelada" ou "Estornada"
    public string Situacao { get; set; } = "";
    // Texto da situação para a tela ("Em aberto", "Paga", "Vencida"...)
    public string SituacaoTexto { get; set; } = "";
    public DateTime? PagaEm { get; set; }
    // Página de pagamento do gateway (só nas pendentes e vencidas)
    public string? LinkPagamento { get; set; }
}
