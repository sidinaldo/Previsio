using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Api.Controllers;

/// <summary>Planos vendidos pela Soft.IO (nome, preço e limites). Só o admin.</summary>
[ApiController]
[Route("api/planos")]
[Authorize(Roles = Perfis.Admin)]
public class PlanosController : PrevisioControllerBase
{
    private readonly PlanosService _planos;

    public PlanosController(PlanosService planos)
    {
        _planos = planos;
    }

    [HttpGet]
    public Task<List<PlanoDto>> Listar(CancellationToken cancelamento)
    {
        return _planos.ListarAsync(cancelamento);
    }

    [HttpPost]
    public async Task<ActionResult<PlanoDto>> Criar(DadosPlanoDto dados, CancellationToken cancelamento)
    {
        return Responder(await _planos.CriarAsync(dados, cancelamento));
    }

    [HttpPut("{planoId:int}")]
    public async Task<ActionResult<PlanoDto>> Alterar(int planoId, DadosPlanoDto dados, CancellationToken cancelamento)
    {
        return Responder(await _planos.AlterarAsync(planoId, dados, cancelamento));
    }
}
