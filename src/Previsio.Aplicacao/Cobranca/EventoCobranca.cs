namespace Previsio.Aplicacao.Cobranca;

/// <summary>Evento do webhook no formato neutro (a Infra converte o do gateway).</summary>
public class EventoCobranca
{
    // Id do evento no gateway (o mesmo evento reenviado é aplicado uma vez só)
    public string Id { get; set; } = "";
    // Nome do evento no gateway, como veio (para o registro)
    public string Nome { get; set; } = "";
    public TipoEventoCobranca Tipo { get; set; }
    public string? AssinaturaGatewayId { get; set; }
    public string? CobrancaGatewayId { get; set; }
    public decimal? Valor { get; set; }
    public DateTime? Vencimento { get; set; }
    public DateTime? PagaEm { get; set; }
    public string? LinkPagamento { get; set; }
}
