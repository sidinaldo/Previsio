namespace Previsio.Core.Entidades;

/// <summary>
/// Fatura (cobrança) mensal de uma assinatura, espelho do gateway. O link leva à página de
/// pagamento do gateway (Pix, boleto ou cartão escolhidos lá).
/// </summary>
public class Fatura
{
    public int Id { get; set; }
    public int AssinaturaId { get; set; }
    public Assinatura? Assinatura { get; set; }
    // Repetido para a consulta por rede não depender da assinatura
    public int ClienteId { get; set; }

    public string GatewayCobrancaId { get; set; } = "";
    public decimal Valor { get; set; }
    public DateTime Vencimento { get; set; }
    public SituacaoFatura Situacao { get; set; } = SituacaoFatura.Pendente;
    public DateTime? PagaEm { get; set; }
    public string? LinkPagamento { get; set; }
    public DateTime AtualizadaEm { get; set; } = DateTime.UtcNow;
}
