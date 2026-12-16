using Previsio.Aplicacao.Cobranca;

namespace Previsio.Aplicacao.Abstracoes;

/// <summary>
/// Gateway de pagamento recorrente (Asaas). O Previsio cria o cliente e a assinatura mensal; o pagador
/// escolhe Pix, boleto ou cartão na página de fatura do gateway, e o Previsio nunca recebe dados de cartão.
/// Chaves vêm da tela "Configurações do SaaS" (ou das variáveis de ambiente); sem elas, Configurado é falso
/// e nada é enviado.
/// </summary>
public interface IGatewayCobranca
{
    bool Configurado { get; }

    /// <summary>Cria o pagador no gateway e devolve o id dele.</summary>
    Task<string> CriarClienteAsync(string nome, string documento, string email, string referencia, CancellationToken cancelamento);

    /// <summary>Cria a assinatura mensal e devolve o id dela.</summary>
    Task<string> CriarAssinaturaAsync(
        string clienteGatewayId, decimal valor, DateTime primeiroVencimento, string descricao, string referencia,
        CancellationToken cancelamento);

    Task CancelarAssinaturaAsync(string assinaturaGatewayId, CancellationToken cancelamento);

    /// <summary>O token que veio no cabeçalho do webhook confere com o configurado.</summary>
    bool TokenWebhookValido(string? token);

    /// <summary>Lê o corpo do webhook no formato neutro; nulo quando o corpo não é um evento.</summary>
    EventoCobranca? LerEvento(string corpo);
}
