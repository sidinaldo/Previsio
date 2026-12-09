namespace Previsio.Core.Entidades;

/// <summary>
/// Evento recebido no webhook do gateway: o id do evento garante que a mesma notificação
/// (o gateway reenvia) seja aplicada uma vez só.
/// </summary>
public class EventoGateway
{
    public int Id { get; set; }
    public string GatewayEventoId { get; set; } = "";
    public string Tipo { get; set; } = "";
    public DateTime RecebidoEm { get; set; } = DateTime.UtcNow;
    // Assinatura afetada (nulo quando o evento não era de uma assinatura do Previsio)
    public int? AssinaturaId { get; set; }
}
