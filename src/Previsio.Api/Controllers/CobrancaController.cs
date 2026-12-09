using Previsio.Core.Abstracoes;
using Previsio.Aplicacao.Comum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Api.Autenticacao;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Api.Controllers;

/// <summary>
/// Plano, assinatura e faturas de cada rede. O admin escolhe o plano e cria a assinatura no Asaas;
/// o dono da rede (gestor) vê plano, uso e faturas com o link de pagamento. O webhook do Asaas
/// mantém faturas e situação em dia.
/// </summary>
[ApiController]
public class CobrancaController : PrevisioControllerBase
{
    // Corpo de webhook maior que isso não é do Asaas
    private const int TamanhoMaximoWebhook = 256 * 1024;

    private readonly CobrancaService _cobranca;
    private readonly IGatewayCobranca _gateway;
    private readonly ILogger<CobrancaController> _logger;

    private readonly IEscopoDados? _escopo;

    public CobrancaController(
        CobrancaService cobranca, IGatewayCobranca gateway, ILogger<CobrancaController> logger, IEscopoDados? escopo = null)
    {
        _escopo = escopo;
        _cobranca = cobranca;
        _gateway = gateway;
        _logger = logger;
    }

    /// <summary>Plano, uso, situação da cobrança e últimas faturas da rede.</summary>
    [HttpGet("api/clientes/{clienteId:int}/plano")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<MeuPlanoDto>> Obter(int clienteId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _cobranca.MeuPlanoAsync(clienteId, cancelamento));
    }

    /// <summary>Plano sem assinatura no gateway (contrato manual); nulo tira o plano.</summary>
    [HttpPut("api/clientes/{clienteId:int}/plano")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<MeuPlanoDto>> DefinirPlano(int clienteId, PlanoDaRedeDto dados, CancellationToken cancelamento)
    {
        return Responder(await _cobranca.DefinirPlanoAsync(clienteId, dados.PlanoId, cancelamento));
    }

    [HttpPost("api/clientes/{clienteId:int}/assinatura")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<MeuPlanoDto>> CriarAssinatura(int clienteId, NovaAssinaturaDto dados, CancellationToken cancelamento)
    {
        return Responder(await _cobranca.CriarAssinaturaAsync(clienteId, dados, cancelamento));
    }

    /// <summary>Cancela no Asaas; a rede segue processando até o fim do período já pago.</summary>
    [HttpDelete("api/clientes/{clienteId:int}/assinatura")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<MeuPlanoDto>> CancelarAssinatura(int clienteId, CancellationToken cancelamento)
    {
        return Responder(await _cobranca.CancelarAssinaturaAsync(clienteId, cancelamento));
    }

    /// <summary>
    /// Webhook do Asaas. Sem o token certo no cabeçalho asaas-access-token responde 401. Evento que o
    /// Previsio não usa, ou de assinatura que não é dele, responde 200 (só registrado), para o Asaas não
    /// pausar a fila.
    /// </summary>
    [HttpPost("api/cobranca/webhook/asaas")]
    [AllowAnonymous]
    public async Task<IActionResult> WebhookAsaas(CancellationToken cancelamento)
    {
        string? token = Request.Headers["asaas-access-token"].FirstOrDefault();
        if (!_gateway.TokenWebhookValido(token))
        {
            return Unauthorized();
        }
        if (Request.ContentLength.HasValue && Request.ContentLength.Value > TamanhoMaximoWebhook)
        {
            return BadRequest();
        }
        string corpo;
        using (var leitor = new StreamReader(Request.Body))
        {
            corpo = await leitor.ReadToEndAsync(cancelamento);
        }
        if (corpo.Length > TamanhoMaximoWebhook)
        {
            return BadRequest();
        }
        EventoCobranca? evento = _gateway.LerEvento(corpo);
        if (evento == null)
        {
            return BadRequest();
        }
        // Webhook sem login: a assinatura é achada pelo id do gateway, em modo sistema
        int? rede;
        using (EscopoDadosOpcional.Sistema(_escopo))
        {
            rede = await _cobranca.AplicarEventoAsync(evento, cancelamento);
        }
        _logger.LogInformation("Webhook Asaas {Evento} ({Id}) aplicado à rede {ClienteId}", evento.Nome, evento.Id, rede);
        return Ok();
    }
}
