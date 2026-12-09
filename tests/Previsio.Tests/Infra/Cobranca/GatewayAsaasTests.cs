using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Cobranca;
using Previsio.Infra.Cobranca;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Infra.Cobranca;

/// <summary>Cliente do Asaas: cabeçalho da chave, corpo das chamadas, erros e leitura do webhook.</summary>
public class GatewayAsaasTests
{
    private HttpRequestMessage? _ultima;
    private string _ultimoCorpo = "";

    private GatewayAsaas Gateway(Func<HttpRequestMessage, HttpResponseMessage> responder, string apiKey = "chave-sandbox")
    {
        var handler = new RespostasFixas(pedido =>
        {
            _ultima = pedido;
            if (pedido.Content != null)
            {
                _ultimoCorpo = pedido.Content.ReadAsStringAsync().Result;
            }
            return responder(pedido);
        });
        var opcoes = new AsaasOptions();
        opcoes.ApiKey = apiKey;
        opcoes.WebhookToken = "token-secreto";
        return new GatewayAsaas(new HttpClient(handler), Options.Create(opcoes), NullLogger<GatewayAsaas>.Instance);
    }

    [Fact]
    public async Task Cria_assinatura_mensal_com_a_chave_no_cabecalho_e_o_pagador_escolhendo_a_forma()
    {
        GatewayAsaas gateway = Gateway(_ => RespostasFixas.Json(HttpStatusCode.OK, "{\"id\":\"sub_123\",\"status\":\"ACTIVE\"}"));

        string id = await gateway.CriarAssinaturaAsync("cus_1", 149.90m, new DateTime(2026, 12, 10), "Previsio - Até 3 CNPJs", "previsio-rede-7", CancellationToken.None);

        Assert.Equal("sub_123", id);
        Assert.Equal(HttpMethod.Post, _ultima!.Method);
        Assert.Equal("https://api-sandbox.asaas.com/v3/subscriptions", _ultima.RequestUri!.ToString());
        Assert.Equal("chave-sandbox", _ultima.Headers.GetValues("access_token").Single());
        Assert.Contains("\"billingType\":\"UNDEFINED\"", _ultimoCorpo);
        Assert.Contains("\"cycle\":\"MONTHLY\"", _ultimoCorpo);
        Assert.Contains("\"nextDueDate\":\"2026-12-10\"", _ultimoCorpo);
        Assert.Contains("\"value\":149.90", _ultimoCorpo);
        Assert.Contains("\"externalReference\":\"previsio-rede-7\"", _ultimoCorpo);
        // Nenhum dado de cartão é enviado pelo Previsio
        Assert.DoesNotContain("creditCard", _ultimoCorpo);
    }

    [Fact]
    public async Task Erro_do_Asaas_vira_mensagem_com_a_descricao()
    {
        GatewayAsaas gateway = Gateway(_ => RespostasFixas.Json(HttpStatusCode.BadRequest,
            "{\"errors\":[{\"code\":\"invalid_cpfCnpj\",\"description\":\"O CPF/CNPJ informado é inválido.\"}]}"));

        GatewayCobrancaException erro = await Assert.ThrowsAsync<GatewayCobrancaException>(
            () => gateway.CriarClienteAsync("Rede", "123", "a@b.com", "ref", CancellationToken.None));

        Assert.Equal("Asaas: O CPF/CNPJ informado é inválido.", erro.Message);
    }

    [Fact]
    public async Task Sem_chave_nao_chama_o_Asaas()
    {
        bool chamou = false;
        GatewayAsaas gateway = Gateway(_ =>
        {
            chamou = true;
            return RespostasFixas.Json(HttpStatusCode.OK, "{}");
        }, apiKey: "");

        Assert.False(gateway.Configurado);
        await Assert.ThrowsAsync<GatewayCobrancaException>(() => gateway.CancelarAssinaturaAsync("sub_1", CancellationToken.None));
        Assert.False(chamou);
    }

    [Fact]
    public void Token_do_webhook_confere_so_quando_igual()
    {
        GatewayAsaas gateway = Gateway(_ => RespostasFixas.Json(HttpStatusCode.OK, "{}"));

        Assert.True(gateway.TokenWebhookValido("token-secreto"));
        Assert.False(gateway.TokenWebhookValido("token-errado"));
        Assert.False(gateway.TokenWebhookValido(null));
    }

    [Fact]
    public void Le_o_webhook_de_pagamento_recebido()
    {
        string corpo = "{\"id\":\"evt_05b708f961d739ea7eba7e4db318f621\",\"event\":\"PAYMENT_RECEIVED\",\"dateCreated\":\"2026-12-10 10:00:00\","
            + "\"payment\":{\"object\":\"payment\",\"id\":\"pay_080225913252\",\"subscription\":\"sub_123\",\"value\":149.9,"
            + "\"dueDate\":\"2026-12-10\",\"paymentDate\":\"2026-12-09\",\"status\":\"RECEIVED\","
            + "\"invoiceUrl\":\"https://sandbox.asaas.com/i/080225913252\",\"campoNovo\":{\"x\":1}}}";

        EventoCobranca evento = GatewayAsaas.Ler(corpo)!;

        Assert.Equal("evt_05b708f961d739ea7eba7e4db318f621", evento.Id);
        Assert.Equal(TipoEventoCobranca.FaturaPaga, evento.Tipo);
        Assert.Equal("sub_123", evento.AssinaturaGatewayId);
        Assert.Equal("pay_080225913252", evento.CobrancaGatewayId);
        Assert.Equal(149.9m, evento.Valor);
        Assert.Equal(new DateTime(2026, 12, 10), evento.Vencimento);
        Assert.Equal(new DateTime(2026, 12, 9), evento.PagaEm);
        Assert.Equal("https://sandbox.asaas.com/i/080225913252", evento.LinkPagamento);
    }

    [Theory]
    [InlineData("PAYMENT_CREATED", TipoEventoCobranca.FaturaCriada)]
    [InlineData("PAYMENT_CONFIRMED", TipoEventoCobranca.FaturaPaga)]
    [InlineData("PAYMENT_OVERDUE", TipoEventoCobranca.FaturaVencida)]
    [InlineData("PAYMENT_DELETED", TipoEventoCobranca.FaturaCancelada)]
    [InlineData("PAYMENT_REFUNDED", TipoEventoCobranca.FaturaEstornada)]
    [InlineData("SUBSCRIPTION_DELETED", TipoEventoCobranca.AssinaturaCancelada)]
    [InlineData("SUBSCRIPTION_INACTIVATED", TipoEventoCobranca.AssinaturaCancelada)]
    [InlineData("PAYMENT_CHECKOUT_VIEWED", TipoEventoCobranca.Outro)]
    public void Traduz_os_eventos_do_Asaas(string evento, TipoEventoCobranca tipo)
    {
        Assert.Equal(tipo, GatewayAsaas.Tipo(evento));
    }

    [Fact]
    public void Le_o_webhook_de_assinatura_cancelada()
    {
        EventoCobranca evento = GatewayAsaas.Ler("{\"id\":\"evt_9\",\"event\":\"SUBSCRIPTION_DELETED\",\"subscription\":{\"id\":\"sub_123\",\"status\":\"INACTIVE\"}}")!;

        Assert.Equal(TipoEventoCobranca.AssinaturaCancelada, evento.Tipo);
        Assert.Equal("sub_123", evento.AssinaturaGatewayId);
        Assert.Null(evento.CobrancaGatewayId);
    }

    [Fact]
    public void Corpo_que_nao_e_evento_e_nulo()
    {
        Assert.Null(GatewayAsaas.Ler("não é json"));
        Assert.Null(GatewayAsaas.Ler("[]"));
        Assert.Null(GatewayAsaas.Ler("{\"id\":\"evt_1\"}"));
    }
}
