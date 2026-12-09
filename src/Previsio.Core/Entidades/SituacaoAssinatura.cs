namespace Previsio.Core.Entidades;

/// <summary>Situação da assinatura no gateway, atualizada pelo webhook.</summary>
public enum SituacaoAssinatura
{
    // Criada no gateway, esperando o primeiro pagamento
    AguardandoPagamento = 0,
    // Em dia
    Ativa = 1,
    // Com fatura vencida e não paga
    Inadimplente = 2,
    // Cancelada no gateway ou pelo admin; a rede segue até o fim do período já pago
    Cancelada = 3
}
