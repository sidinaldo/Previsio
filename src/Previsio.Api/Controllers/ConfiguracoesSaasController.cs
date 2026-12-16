using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.ConfiguracoesSaas;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;

namespace Previsio.Api.Controllers;

/// <summary>
/// Configurações do SaaS: entrada de notas (caixa do Previsio), e-mail de saída, Asaas, prazos da cobrança e
/// WhatsApp. Só o admin da Soft.IO.
/// Cada seção é salva sozinha; senhas e chaves entram, mas nunca saem.
/// </summary>
[ApiController]
[Route("api/configuracoes-saas")]
[Authorize(Roles = Perfis.Admin)]
public class ConfiguracoesSaasController : PrevisioControllerBase
{
    private readonly ConfiguracoesSaasService _configuracoes;
    private readonly CaixaPrevisioConfiguracaoService _caixa;

    public ConfiguracoesSaasController(ConfiguracoesSaasService configuracoes, CaixaPrevisioConfiguracaoService caixa)
    {
        _configuracoes = configuracoes;
        _caixa = caixa;
    }

    /// <summary>Entrada de notas: a caixa do Previsio (endereço, IMAP e token do Email Worker).</summary>
    [HttpGet("caixa-previsio")]
    public Task<CaixaPrevisioConfiguracaoDto> ObterCaixaPrevisio(CancellationToken cancelamento)
    {
        return _caixa.ObterAsync(cancelamento);
    }

    /// <summary>Grava a caixa; endereço, servidor e usuário vazios desligam. Senha e token entram, mas nunca saem.</summary>
    [HttpPut("caixa-previsio")]
    public async Task<ActionResult<CaixaPrevisioConfiguracaoDto>> SalvarCaixaPrevisio(DadosCaixaPrevisioDto dados, CancellationToken cancelamento)
    {
        return Responder(await _caixa.SalvarAsync(dados, cancelamento));
    }

    /// <summary>
    /// Entra na caixa com os dados digitados, sem ler nem gravar nada.
    /// Responde 200 com Conectou = false e o motivo quando o servidor recusa.
    /// </summary>
    [HttpPost("caixa-previsio/testar")]
    public async Task<ActionResult<ResultadoTesteEmailDto>> TestarCaixaPrevisio(DadosCaixaPrevisioDto dados, CancellationToken cancelamento)
    {
        return Responder(await _caixa.TestarAsync(dados, cancelamento));
    }

    [HttpGet]
    public Task<ConfiguracoesSaasDto> Obter(CancellationToken cancelamento)
    {
        return _configuracoes.ObterAsync(cancelamento);
    }

    [HttpPut("smtp")]
    public async Task<ActionResult<ConfiguracoesSaasDto>> SalvarSmtp(DadosSmtpDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracoes.SalvarSmtpAsync(dados, cancelamento));
    }

    [HttpPut("asaas")]
    public async Task<ActionResult<ConfiguracoesSaasDto>> SalvarAsaas(DadosAsaasDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracoes.SalvarAsaasAsync(dados, cancelamento));
    }

    [HttpPut("cobranca")]
    public async Task<ActionResult<ConfiguracoesSaasDto>> SalvarCobranca(DadosCobrancaDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracoes.SalvarCobrancaAsync(dados, cancelamento));
    }

    [HttpPut("whatsapp")]
    public async Task<ActionResult<ConfiguracoesSaasDto>> SalvarWhatsApp(DadosWhatsAppDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracoes.SalvarWhatsAppAsync(dados, cancelamento));
    }

    /// <summary>
    /// Manda um e-mail de teste para o admin logado com os dados digitados, sem gravar.
    /// Responde 200 com Conectou = false e o motivo quando o servidor recusa.
    /// </summary>
    [HttpPost("smtp/testar")]
    public async Task<ActionResult<ResultadoTesteEmailDto>> TestarSmtp(DadosSmtpDto dados, CancellationToken cancelamento)
    {
        string para = User.FindFirstValue(ClaimsPrevisio.Email) ?? "";
        return Responder(await _configuracoes.TestarSmtpAsync(dados, para, cancelamento));
    }

    /// <summary>Confere a chave da API no ambiente escolhido (consulta só leitura no Asaas).</summary>
    [HttpPost("asaas/testar")]
    public async Task<ActionResult<ResultadoTesteEmailDto>> TestarAsaas(DadosAsaasDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracoes.TestarAsaasAsync(dados, cancelamento));
    }

    /// <summary>Confere a chave e se a instância está com o WhatsApp conectado.</summary>
    [HttpPost("whatsapp/testar")]
    public async Task<ActionResult<ResultadoTesteEmailDto>> TestarWhatsApp(DadosWhatsAppDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracoes.TestarWhatsAppAsync(dados, cancelamento));
    }
}
