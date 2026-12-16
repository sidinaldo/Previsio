using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;

namespace Previsio.Api.Controllers;

/// <summary>
/// Servidor da caixa única do Previsio, para onde as redes encaminham as notas. Só o admin da Soft.IO.
/// A senha entra, mas nunca sai.
/// </summary>
[ApiController]
[Route("api/caixa-previsio")]
[Authorize(Roles = Perfis.Admin)]
public class CaixaPrevisioController : PrevisioControllerBase
{
    private readonly CaixaPrevisioConfiguracaoService _configuracao;

    public CaixaPrevisioController(CaixaPrevisioConfiguracaoService configuracao)
    {
        _configuracao = configuracao;
    }

    [HttpGet]
    public Task<CaixaPrevisioConfiguracaoDto> Obter(CancellationToken cancelamento)
    {
        return _configuracao.ObterAsync(cancelamento);
    }

    /// <summary>Grava o servidor; endereço, servidor e usuário vazios desligam a caixa.</summary>
    [HttpPut]
    public async Task<ActionResult<CaixaPrevisioConfiguracaoDto>> Salvar(DadosCaixaPrevisioDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracao.SalvarAsync(dados, cancelamento));
    }

    /// <summary>
    /// Conecta e entra na caixa com os dados digitados, sem ler nem gravar nada.
    /// Responde 200 com Conectou = false e o motivo quando o servidor recusa.
    /// </summary>
    [HttpPost("testar")]
    public async Task<ActionResult<ResultadoTesteEmailDto>> Testar(DadosCaixaPrevisioDto dados, CancellationToken cancelamento)
    {
        return Responder(await _configuracao.TestarAsync(dados, cancelamento));
    }
}
