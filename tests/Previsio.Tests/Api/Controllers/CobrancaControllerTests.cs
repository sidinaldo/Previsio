using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Api.Controllers;

/// <summary>Webhook do Asaas (token, eventos desconhecidos) e isolamento das rotas de plano por rede.</summary>
public class CobrancaControllerTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly GatewayCobrancaDeTeste _gateway = new GatewayCobrancaDeTeste();

    private CobrancaController Controller(ControllerContext contexto)
    {
        var controller = new CobrancaController(
            ServicosDeTeste.Cobranca(_db, _gateway, _relogio), _gateway, NullLogger<CobrancaController>.Instance);
        controller.ControllerContext = contexto;
        return controller;
    }

    private CobrancaController Webhook(string corpo, string? token)
    {
        var http = new DefaultHttpContext();
        byte[] bytes = Encoding.UTF8.GetBytes(corpo);
        http.Request.Body = new MemoryStream(bytes);
        http.Request.ContentLength = bytes.Length;
        if (token != null)
        {
            http.Request.Headers["asaas-access-token"] = token;
        }
        var contexto = new ControllerContext();
        contexto.HttpContext = http;
        return Controller(contexto);
    }

    private Assinatura RedeAssinada()
    {
        var plano = new Plano();
        plano.Nome = "Até 3 CNPJs";
        plano.PrecoMensal = 149.90m;
        plano.LimiteCnpjs = 3;
        _db.Planos.Add(plano);
        var rede = new Cliente();
        rede.Nome = "Rede Alfa";
        rede.Contrato = SituacaoContrato.EmTeste;
        rede.TesteTerminaEm = new DateTime(2026, 11, 26, 3, 0, 0, DateTimeKind.Utc);
        rede.Plano = plano;
        _db.Clientes.Add(rede);
        var assinatura = new Assinatura();
        assinatura.Cliente = rede;
        assinatura.Plano = plano;
        assinatura.GatewayClienteId = "cus_1";
        assinatura.GatewayAssinaturaId = "sub_123";
        assinatura.Valor = 149.90m;
        assinatura.PagadorDocumento = "11222333000181";
        assinatura.PagadorEmail = "financeiro@alfa.com.br";
        assinatura.CriadaEm = _relogio.Agora.UtcDateTime;
        _db.Assinaturas.Add(assinatura);
        _db.SaveChanges();
        return assinatura;
    }

    private static string Pagamento(string evento, string id)
    {
        return "{\"id\":\"" + id + "\",\"event\":\"" + evento + "\",\"payment\":{\"id\":\"pay_1\",\"subscription\":\"sub_123\","
            + "\"value\":149.9,\"dueDate\":\"2026-11-11\",\"paymentDate\":\"2026-11-11\",\"invoiceUrl\":\"https://sandbox.asaas.com/i/1\"}}";
    }

    [Fact]
    public async Task Webhook_sem_o_token_certo_responde_401_e_nao_muda_nada()
    {
        Assinatura assinatura = RedeAssinada();

        IActionResult semToken = await Webhook(Pagamento("PAYMENT_RECEIVED", "evt_1"), null).WebhookAsaas(CancellationToken.None);
        IActionResult tokenErrado = await Webhook(Pagamento("PAYMENT_RECEIVED", "evt_1"), "outro").WebhookAsaas(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(semToken);
        Assert.IsType<UnauthorizedResult>(tokenErrado);
        Assert.Empty(_db.Faturas);
        Assert.Equal(SituacaoContrato.EmTeste, _db.Clientes.Single().Contrato);
        Assert.Equal(SituacaoAssinatura.AguardandoPagamento, assinatura.Situacao);
    }

    [Fact]
    public async Task Webhook_de_pagamento_marca_a_rede_como_contratada()
    {
        RedeAssinada();

        IActionResult resposta = await Webhook(Pagamento("PAYMENT_RECEIVED", "evt_1"), _gateway.Token).WebhookAsaas(CancellationToken.None);

        Assert.IsType<OkResult>(resposta);
        Assert.Equal(SituacaoContrato.Contratado, _db.Clientes.Single().Contrato);
        Assert.Equal(SituacaoAssinatura.Ativa, _db.Assinaturas.Single().Situacao);
    }

    [Fact]
    public async Task Webhook_de_vencimento_deixa_inadimplente()
    {
        RedeAssinada();

        await Webhook(Pagamento("PAYMENT_OVERDUE", "evt_2"), _gateway.Token).WebhookAsaas(CancellationToken.None);

        Assert.Equal(SituacaoAssinatura.Inadimplente, _db.Assinaturas.Single().Situacao);
        Assert.Equal(SituacaoFatura.Vencida, _db.Faturas.Single().Situacao);
    }

    [Fact]
    public async Task Webhook_de_assinatura_cancelada_cancela()
    {
        RedeAssinada();

        await Webhook("{\"id\":\"evt_3\",\"event\":\"SUBSCRIPTION_DELETED\",\"subscription\":{\"id\":\"sub_123\"}}", _gateway.Token)
            .WebhookAsaas(CancellationToken.None);

        Assert.Equal(SituacaoAssinatura.Cancelada, _db.Assinaturas.Single().Situacao);
    }

    [Fact]
    public async Task Evento_desconhecido_responde_200_e_so_registra()
    {
        RedeAssinada();

        IActionResult resposta = await Webhook("{\"id\":\"evt_4\",\"event\":\"PAYMENT_CHECKOUT_VIEWED\",\"payment\":{\"id\":\"pay_1\",\"subscription\":\"sub_123\"}}", _gateway.Token)
            .WebhookAsaas(CancellationToken.None);

        Assert.IsType<OkResult>(resposta);
        Assert.Single(_db.EventosGateway);
        Assert.Empty(_db.Faturas);
        Assert.Equal(SituacaoContrato.EmTeste, _db.Clientes.Single().Contrato);
    }

    [Fact]
    public async Task Corpo_invalido_responde_400()
    {
        IActionResult resposta = await Webhook("isso não é json", _gateway.Token).WebhookAsaas(CancellationToken.None);

        Assert.IsType<BadRequestResult>(resposta);
    }

    [Fact]
    public async Task Gestor_ve_o_plano_da_propria_rede_e_nao_o_de_outra()
    {
        Assinatura assinatura = RedeAssinada();
        var outra = new Cliente();
        outra.Nome = "Rede Beta";
        _db.Clientes.Add(outra);
        _db.SaveChanges();
        ControllerContext contexto = UsuarioDeTeste.Gestor(assinatura.ClienteId, 20);

        ActionResult<MeuPlanoDto> propria = await Controller(contexto).Obter(assinatura.ClienteId, CancellationToken.None);
        ActionResult<MeuPlanoDto> alheia = await Controller(contexto).Obter(outra.Id, CancellationToken.None);

        Assert.Equal("Até 3 CNPJs", propria.Value!.Plano!.Nome);
        Assert.Equal("AguardandoPagamento", propria.Value.Assinatura!.Situacao);
        Assert.IsType<NotFoundObjectResult>(alheia.Result);
    }
}
