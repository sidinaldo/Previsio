namespace Previsio.Core.Entidades;

/// <summary>
/// Assinatura mensal de uma rede no gateway de pagamento (Asaas). O Previsio guarda só os ids
/// do gateway, o pagador (documento e e-mail) e a situação: nunca dados de cartão.
/// Uma rede tem no máximo uma assinatura não cancelada; as canceladas ficam de histórico.
/// </summary>
public class Assinatura
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public int PlanoId { get; set; }
    public Plano? Plano { get; set; }

    public string GatewayClienteId { get; set; } = "";
    public string GatewayAssinaturaId { get; set; } = "";
    public decimal Valor { get; set; }
    // CPF ou CNPJ e e-mail de quem paga (o gateway exige para emitir boleto e Pix)
    public string PagadorDocumento { get; set; } = "";
    public string PagadorEmail { get; set; } = "";

    public SituacaoAssinatura Situacao { get; set; } = SituacaoAssinatura.AguardandoPagamento;
    // Vencimento da fatura vencida mais antiga ainda não paga (início da inadimplência)
    public DateTime? InadimplenteDesde { get; set; }
    // Até quando o que foi pago cobre (vencimento da última fatura paga + 1 mês)
    public DateTime? PagaAte { get; set; }
    public DateTime CriadaEm { get; set; } = DateTime.UtcNow;
    public DateTime? CanceladaEm { get; set; }

    public List<Fatura> Faturas { get; set; } = new List<Fatura>();
}
