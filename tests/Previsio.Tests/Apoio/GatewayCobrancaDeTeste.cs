using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Cobranca;

namespace Previsio.Tests.Apoio;

/// <summary>
/// Faz o papel do Asaas nos testes de serviço: devolve ids fixos e guarda o que foi pedido.
/// A leitura do webhook é a do GatewayAsaas de verdade (testada à parte).
/// </summary>
public class GatewayCobrancaDeTeste : IGatewayCobranca
{
    public bool Configurado { get; set; } = true;
    public string? Erro { get; set; }
    public string Token { get; set; } = "token-webhook";
    public List<string> Chamadas { get; } = new List<string>();
    public decimal? UltimoValor { get; private set; }
    public DateTime? UltimoVencimento { get; private set; }
    private int _sequencia;

    public Task<string> CriarClienteAsync(string nome, string documento, string email, string referencia, CancellationToken cancelamento)
    {
        Falhar();
        _sequencia++;
        Chamadas.Add("cliente " + documento + " " + email + " " + referencia);
        return Task.FromResult("cus_" + _sequencia);
    }

    public Task<string> CriarAssinaturaAsync(
        string clienteGatewayId, decimal valor, DateTime primeiroVencimento, string descricao, string referencia,
        CancellationToken cancelamento)
    {
        Falhar();
        _sequencia++;
        UltimoValor = valor;
        UltimoVencimento = primeiroVencimento;
        Chamadas.Add("assinatura " + clienteGatewayId + " " + descricao);
        return Task.FromResult("sub_" + _sequencia);
    }

    public Task CancelarAssinaturaAsync(string assinaturaGatewayId, CancellationToken cancelamento)
    {
        Falhar();
        Chamadas.Add("cancelar " + assinaturaGatewayId);
        return Task.CompletedTask;
    }

    public bool TokenWebhookValido(string? token)
    {
        return token == Token;
    }

    public EventoCobranca? LerEvento(string corpo)
    {
        return Previsio.Infra.Cobranca.GatewayAsaas.Ler(corpo);
    }

    private void Falhar()
    {
        if (Erro != null)
        {
            throw new GatewayCobrancaException(Erro);
        }
    }
}
