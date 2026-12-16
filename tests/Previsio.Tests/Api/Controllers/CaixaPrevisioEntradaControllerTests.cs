using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Infra.Email;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Api.Controllers;

/// <summary>
/// Entrada da caixa do Previsio pelo Email Worker: sem login, só com o token; o e-mail bruto vira nota na
/// rede do código do envelope. Qualquer resposta que não seja 2xx faz o Worker guardar o e-mail na reserva.
/// </summary>
public class CaixaPrevisioEntradaControllerTests : IDisposable
{
    private const string Token = "0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string CodigoA = "aaaaaaaaaa";
    private readonly CenarioEncaminhamento _cenario = new CenarioEncaminhamento();
    private readonly List<IServiceScope> _escopos = new List<IServiceScope>();

    public CaixaPrevisioEntradaControllerTests()
    {
        // Token da configuração do servidor (a tela nunca foi salva)
        _cenario.Opcoes.TokenEntrada = Token;
    }

    private CaixaPrevisioEntradaController Controller(byte[] corpo, string? token, string? destinatario)
    {
        IServiceScope escopo = _cenario.NovoEscopo();
        _escopos.Add(escopo);
        var controller = new CaixaPrevisioEntradaController(
            escopo.ServiceProvider.GetRequiredService<CaixaPrevisioConfiguracaoService>(),
            escopo.ServiceProvider.GetRequiredService<CaixaPrevisioService>(),
            new LeitorEmailBrutoMimeKit());
        var http = new DefaultHttpContext();
        http.Request.Method = "POST";
        http.Request.ContentType = "message/rfc822";
        http.Request.Body = new MemoryStream(corpo);
        http.Request.ContentLength = corpo.Length;
        if (token != null)
        {
            http.Request.Headers[CaixaPrevisioEntradaController.CabecalhoToken] = token;
        }
        if (destinatario != null)
        {
            http.Request.Headers[CaixaPrevisioEntradaController.CabecalhoDestinatario] = destinatario;
        }
        controller.ControllerContext = new ControllerContext();
        controller.ControllerContext.HttpContext = http;
        return controller;
    }

    // Como chega ao Cloudflare num encaminhamento automático: o "Para" é o do e-mail original
    private static byte[] EmailComXml()
    {
        var mensagem = new MimeMessage();
        mensagem.MessageId = "nfe-92001@alfa.com.br";
        mensagem.From.Add(new MailboxAddress("Faturamento Alfa", "nf@alfa.com.br"));
        mensagem.To.Add(new MailboxAddress("Compras", "compras@cliente.com.br"));
        mensagem.Subject = "NF-e 92001";
        var corpo = new Multipart("mixed");
        corpo.Add(new TextPart("plain") { Text = "Segue a nota." });
        corpo.Add(new MimePart("application", "xml")
        {
            Content = new MimeContent(new MemoryStream(CenarioEncaminhamento.XmlExemplo())),
            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
            ContentTransferEncoding = ContentEncoding.Base64,
            FileName = "nfe-92001.xml"
        });
        mensagem.Body = corpo;
        using var memoria = new MemoryStream();
        mensagem.WriteTo(memoria);
        return memoria.ToArray();
    }

    private static string Para(string codigo)
    {
        return "notas+" + codigo + "@previsio.softioconsultoria.com.br";
    }

    [Fact]
    public async Task Email_bruto_com_o_token_certo_vira_nota_da_rede_do_envelope()
    {
        Cliente rede = _cenario.Rede("Alfa", CodigoA);

        IActionResult resposta = await Controller(EmailComXml(), Token, Para(CodigoA)).Receber(CancellationToken.None);

        OkObjectResult ok = Assert.IsType<OkObjectResult>(resposta);
        EntradaCaixaPrevisioDto entrada = Assert.IsType<EntradaCaixaPrevisioDto>(ok.Value);
        Assert.Equal(CaixaPrevisioService.ResultadoLido, entrada.Resultado);
        using PrevisioDbContext db = _cenario.Sistema();
        NotaFiscal nota = db.NotasFiscais.Single();
        Assert.Equal(rede.Id, nota.ClienteId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("token-errado-token-errado-token-errado-123")]
    public async Task Sem_o_token_certo_responde_401_e_nao_le_o_email(string? token)
    {
        _cenario.Rede("Alfa", CodigoA);

        IActionResult resposta = await Controller(EmailComXml(), token, Para(CodigoA)).Receber(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(resposta);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
        Assert.Empty(db.CaixasPrevisio);
    }

    [Fact]
    public async Task Sem_token_configurado_nada_entra()
    {
        _cenario.Opcoes.TokenEntrada = "";
        _cenario.Rede("Alfa", CodigoA);

        IActionResult resposta = await Controller(EmailComXml(), Token, Para(CodigoA)).Receber(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(resposta);
    }

    [Fact]
    public async Task Corpo_vazio_responde_400()
    {
        IActionResult resposta = await Controller(Array.Empty<byte>(), Token, Para(CodigoA)).Receber(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(resposta);
    }

    [Fact]
    public async Task Sem_codigo_responde_200_e_conta_na_saude()
    {
        _cenario.Rede("Alfa", CodigoA);

        IActionResult resposta = await Controller(EmailComXml(), Token, "notas@previsio.softioconsultoria.com.br")
            .Receber(CancellationToken.None);

        OkObjectResult ok = Assert.IsType<OkObjectResult>(resposta);
        Assert.Equal(CaixaPrevisioService.ResultadoSemCodigo, Assert.IsType<EntradaCaixaPrevisioDto>(ok.Value).Resultado);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Equal(1, db.CaixasPrevisio.Single().EmailsSemCodigo);
    }

    [Fact]
    public async Task Com_a_caixa_sem_endereco_responde_503_para_o_worker_guardar_na_reserva()
    {
        _cenario.Opcoes.Endereco = "";
        _cenario.Rede("Alfa", CodigoA);

        IActionResult resposta = await Controller(EmailComXml(), Token, Para(CodigoA)).Receber(CancellationToken.None);

        ObjectResult erro = Assert.IsType<ObjectResult>(resposta);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, erro.StatusCode);
    }

    [Fact]
    public async Task Texto_que_nao_e_email_nao_vira_nota()
    {
        _cenario.Rede("Alfa", CodigoA);
        byte[] lixo = Encoding.UTF8.GetBytes("isto não é um e-mail");

        IActionResult resposta = await Controller(lixo, Token, Para(CodigoA)).Receber(CancellationToken.None);

        // O MimeKit aceita quase tudo como e-mail; sem anexo, nada vira nota
        Assert.True(resposta is BadRequestObjectResult || resposta is OkObjectResult);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
    }

    public void Dispose()
    {
        foreach (IServiceScope escopo in _escopos)
        {
            escopo.Dispose();
        }
        _cenario.Dispose();
    }
}
