using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;

namespace Previsio.Api.Controllers;

/// <summary>
/// Entrada da caixa do Previsio pelo Email Worker do Cloudflare (deploy/cloudflare-email-worker): o Worker
/// recebe o e-mail mandado para notas+código@... e o entrega aqui, bruto, com o token gravado na tela
/// "Entrada de notas" das Configurações do SaaS. Sem login. Qualquer resposta diferente de 2xx faz o Worker mandar o e-mail para a
/// caixa reserva (ou devolver erro temporário ao remetente, que tenta de novo).
/// </summary>
[ApiController]
public class CaixaPrevisioEntradaController : PrevisioControllerBase
{
    public const string CabecalhoToken = "X-Previsio-Token";
    // O destinatário do envelope (notas+código@...): o "Para" do e-mail é o original num encaminhamento
    public const string CabecalhoDestinatario = "X-Previsio-Destinatario";
    // O Cloudflare recebe e-mails de até 25 MiB; o resto é folga
    public const int TamanhoMaximo = 30 * 1024 * 1024;

    private readonly CaixaPrevisioConfiguracaoService _configuracao;
    private readonly CaixaPrevisioService _caixa;
    private readonly ILeitorEmailBruto _leitor;

    public CaixaPrevisioEntradaController(
        CaixaPrevisioConfiguracaoService configuracao, CaixaPrevisioService caixa, ILeitorEmailBruto leitor)
    {
        _configuracao = configuracao;
        _caixa = caixa;
        _leitor = leitor;
    }

    /// <summary>
    /// Recebe um e-mail bruto (message/rfc822). 401 sem o token certo, 400 se o corpo não é um e-mail,
    /// 503 com a caixa desligada; 200 com o resultado (lido, sem-codigo ou rede-parada) nos demais casos.
    /// </summary>
    [HttpPost("api/caixa-previsio/entrada")]
    [AllowAnonymous]
    [RequestSizeLimit(TamanhoMaximo)]
    public async Task<IActionResult> Receber(CancellationToken cancelamento)
    {
        string? token = Request.Headers[CabecalhoToken].FirstOrDefault();
        if (!await _configuracao.TokenEntradaValidoAsync(token, cancelamento))
        {
            return Unauthorized();
        }
        if (Request.ContentLength.HasValue && Request.ContentLength.Value > TamanhoMaximo)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        using var conteudo = new MemoryStream();
        await Request.Body.CopyToAsync(conteudo, cancelamento);
        if (conteudo.Length == 0)
        {
            return BadRequest("Envie o e-mail bruto (message/rfc822) no corpo.");
        }
        conteudo.Position = 0;
        EmailRecebido? email = await _leitor.LerAsync(conteudo, cancelamento);
        if (email == null)
        {
            return BadRequest("O corpo não é um e-mail (MIME).");
        }

        string? destinatario = Request.Headers[CabecalhoDestinatario].FirstOrDefault();
        string resultado = await _caixa.ReceberAsync(email, destinatario, cancelamento);
        if (resultado == CaixaPrevisioService.ResultadoDesligada)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "A caixa do Previsio está desligada.");
        }
        var resposta = new EntradaCaixaPrevisioDto();
        resposta.Resultado = resultado;
        return Ok(resposta);
    }
}
