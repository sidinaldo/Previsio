using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.ConfiguracoesSaas;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Api.Controllers;

/// <summary>
/// Configurações do SaaS: e-mail de saída, Asaas, prazos da cobrança e WhatsApp. Só o admin da Soft.IO.
/// Cada seção é salva sozinha; senhas e chaves entram, mas nunca saem.
/// </summary>
[ApiController]
[Route("api/configuracoes-saas")]
[Authorize(Roles = Perfis.Admin)]
public class ConfiguracoesSaasController : PrevisioControllerBase
{
    private readonly ConfiguracoesSaasService _configuracoes;

    public ConfiguracoesSaasController(ConfiguracoesSaasService configuracoes)
    {
        _configuracoes = configuracoes;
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
