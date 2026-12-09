namespace Previsio.Core.Entidades;

/// <summary>Situação de uma fatura (cobrança) da assinatura no gateway.</summary>
public enum SituacaoFatura
{
    Pendente = 0,
    Paga = 1,
    Vencida = 2,
    Cancelada = 3,
    Estornada = 4
}
