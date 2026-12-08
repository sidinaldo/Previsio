using Microsoft.AspNetCore.Mvc;
using Previsio.Core.Painel.Modelos;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Painel;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Comum;
using Previsio.Api.Autenticacao;

namespace Previsio.Api.Controllers;

[ApiController]
[PermiteClienteFinal]
public class PainelController : PrevisioControllerBase
{
    private readonly PainelService _painel;
    private readonly AcessoEmpresaService _acesso;
    private readonly EscopoClienteFinalService _escopo;

    public PainelController(PainelService painel, AcessoEmpresaService acesso, EscopoClienteFinalService escopo)
    {
        _painel = painel;
        _acesso = acesso;
        _escopo = escopo;
    }

    /// <summary>
    /// Visão consolidada: total dos próximos N dias, por semana e por empresa.
    /// Rede BPO: com "clienteFinalId", o painel só das empresas desse cliente final (0 = as sem cliente
    /// final); sem ele, um total por cliente final, sem misturar. O usuário de cliente final vê sempre o dele.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/painel")]
    public async Task<ActionResult<ResumoPainel>> Resumo(
        int clienteId, [FromQuery] int dias, [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return Forbid();
        }
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        if (!escopo.Sucesso)
        {
            return Erro(escopo);
        }

        if (!escopo.Valor.HasValue)
        {
            bool bpo = await _escopo.EhBpoAsync(clienteId, cancelamento);
            if (bpo)
            {
                return await _painel.ResumoPorClienteFinalAsync(clienteId, dias, cancelamento);
            }
            return await _painel.ResumoAsync(clienteId, dias, cancelamento);
        }

        ResumoPainel resumo = await _painel.ResumoAsync(clienteId, dias, escopo.Valor, cancelamento);
        resumo.ClienteFinalNome = await _escopo.NomeAsync(escopo.Valor, cancelamento);
        return resumo;
    }

    /// <summary>
    /// Vencimentos de uma empresa agrupados por dia.
    /// </summary>
    [HttpGet("api/empresas/{empresaId:int}/vencimentos")]
    public async Task<ActionResult<List<VencimentoDiaDto>>> Vencimentos(int empresaId, [FromQuery] int dias, CancellationToken cancelamento)
    {
        bool permitido = await _acesso.PodeAcessarAsync(User, empresaId, cancelamento);
        if (!permitido)
        {
            return NotFound(EmpresasService.MensagemNaoEncontrada);
        }
        // Usuário de cliente final: empresa de outro cliente final do mesmo BPO responde 403
        bool noEscopo = await _escopo.EmpresaNoEscopoAsync(User, empresaId, cancelamento);
        if (!noEscopo)
        {
            return Forbid();
        }

        return await _painel.VencimentosAsync(empresaId, dias, cancelamento);
    }
}
