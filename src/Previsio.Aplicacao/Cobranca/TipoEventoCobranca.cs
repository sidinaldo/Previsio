namespace Previsio.Aplicacao.Cobranca;

/// <summary>Eventos do gateway que mudam algo no Previsio; os outros são registrados e ignorados.</summary>
public enum TipoEventoCobranca
{
    Outro = 0,
    // Fatura nova ou alterada (valor, vencimento)
    FaturaCriada = 1,
    // Pagamento confirmado ou recebido
    FaturaPaga = 2,
    FaturaVencida = 3,
    // Fatura removida no gateway
    FaturaCancelada = 4,
    FaturaEstornada = 5,
    // Assinatura removida ou inativada no gateway
    AssinaturaCancelada = 6
}
