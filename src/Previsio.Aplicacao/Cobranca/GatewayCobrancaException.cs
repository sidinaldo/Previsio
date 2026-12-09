namespace Previsio.Aplicacao.Cobranca;

/// <summary>O gateway recusou o pedido ou não respondeu; a mensagem é para a tela do admin.</summary>
public class GatewayCobrancaException : Exception
{
    public GatewayCobrancaException(string mensagem, Exception? interna = null) : base(mensagem, interna)
    {
    }
}
