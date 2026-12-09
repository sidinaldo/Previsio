using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Exportacao;
using Previsio.Aplicacao.Relatorios;
using Previsio.Aplicacao.Bpo;
using Previsio.Api.Autenticacao;

namespace Previsio.Api.Controllers;

/// <summary>
/// Relatórios executivos: o Dossiê financeiro da rede (tela e planilha). O PDF é a impressão da tela.
/// </summary>
[ApiController]
public class RelatoriosController : PrevisioControllerBase
{
    private readonly DossieService _dossie;
    private readonly EscopoClienteFinalService _escopo;
    private readonly RelatoriosFinanceirosService _financeiros;

    public RelatoriosController(DossieService dossie, EscopoClienteFinalService escopo, RelatoriosFinanceirosService financeiros)
    {
        _dossie = dossie;
        _escopo = escopo;
        _financeiros = financeiros;
    }

    /// <summary>
    /// Projeção de 30, 60 ou 90 dias ("dias"), auditoria e comparativo do período (de/ate; sem eles, o mês atual).
    /// Rede BPO: "clienteFinalId" gera o dossiê só desse cliente final; o usuário de cliente final recebe sempre o dele.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/dossie")]
    [PermiteClienteFinal]
    public async Task<ActionResult<DossieDto>> Obter(
        int clienteId, [FromQuery] int? dias, [FromQuery] DateTime? de, [FromQuery] DateTime? ate,
        [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        if (!escopo.Sucesso)
        {
            return Erro(escopo);
        }
        return Responder(await _dossie.MontarAsync(clienteId, dias ?? 30, de, ate, escopo.Valor, cancelamento));
    }

    /// <summary>Planilha do dossiê: uma aba por bloco e as contas a pagar do período.</summary>
    [HttpGet("api/clientes/{clienteId:int}/dossie/exportar")]
    [PermiteClienteFinal]
    public async Task<IActionResult> Exportar(
        int clienteId, [FromQuery] int? dias, [FromQuery] DateTime? de, [FromQuery] DateTime? ate,
        [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        if (!escopo.Sucesso)
        {
            return Erro(escopo);
        }
        Resultado<ArquivoExportado> resultado = await _dossie.ExportarAsync(clienteId, dias ?? 30, de, ate, escopo.Valor, cancelamento);
        return Responder(resultado, arquivo => File(arquivo.Conteudo, ArquivoExportado.TipoXlsx, arquivo.Nome));
    }

    /// <summary>
    /// DRE simples pelo regime de vencimento: receitas recebidas − despesas pagas por categoria = resultado,
    /// consolidado e por empresa, mês a mês. Período de/ate como no dossiê (sem eles, o mês atual);
    /// "empresaId" restringe a uma empresa da rede; rede BPO, "clienteFinalId" como no dossiê.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/dre")]
    [PermiteClienteFinal]
    public async Task<ActionResult<DreDto>> Dre(
        int clienteId, [FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] int? empresaId,
        [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        ActionResult? erro = await ConferirRecorteAsync(clienteId, empresaId, clienteFinalId, cancelamento);
        if (erro != null)
        {
            return erro;
        }
        int? escopo = await EscopoAsync(clienteId, clienteFinalId, cancelamento);
        return Responder(await _financeiros.DreAsync(clienteId, de, ate, empresaId, escopo, cancelamento));
    }

    [HttpGet("api/clientes/{clienteId:int}/dre/exportar")]
    [PermiteClienteFinal]
    public async Task<IActionResult> ExportarDre(
        int clienteId, [FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] int? empresaId,
        [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        ActionResult? erro = await ConferirRecorteAsync(clienteId, empresaId, clienteFinalId, cancelamento);
        if (erro != null)
        {
            return erro;
        }
        int? escopo = await EscopoAsync(clienteId, clienteFinalId, cancelamento);
        Resultado<ArquivoExportado> resultado = await _financeiros.ExportarDreAsync(clienteId, de, ate, empresaId, escopo, cancelamento);
        return Responder(resultado, arquivo => File(arquivo.Conteudo, ArquivoExportado.TipoXlsx, arquivo.Nome));
    }

    /// <summary>
    /// Realizado × previsto por mês e por categoria (previsto = tudo que vence no mês; realizado = o já pago
    /// ou recebido), com destaque para o desvio acima do limite da rede. Mesmos filtros do DRE.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/realizado-previsto")]
    [PermiteClienteFinal]
    public async Task<ActionResult<RealizadoPrevistoDto>> RealizadoPrevisto(
        int clienteId, [FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] int? empresaId,
        [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        ActionResult? erro = await ConferirRecorteAsync(clienteId, empresaId, clienteFinalId, cancelamento);
        if (erro != null)
        {
            return erro;
        }
        int? escopo = await EscopoAsync(clienteId, clienteFinalId, cancelamento);
        return Responder(await _financeiros.RealizadoPrevistoAsync(clienteId, de, ate, empresaId, escopo, cancelamento));
    }

    [HttpGet("api/clientes/{clienteId:int}/realizado-previsto/exportar")]
    [PermiteClienteFinal]
    public async Task<IActionResult> ExportarRealizadoPrevisto(
        int clienteId, [FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] int? empresaId,
        [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        ActionResult? erro = await ConferirRecorteAsync(clienteId, empresaId, clienteFinalId, cancelamento);
        if (erro != null)
        {
            return erro;
        }
        int? escopo = await EscopoAsync(clienteId, clienteFinalId, cancelamento);
        Resultado<ArquivoExportado> resultado = await _financeiros.ExportarRealizadoPrevistoAsync(
            clienteId, de, ate, empresaId, escopo, cancelamento);
        return Responder(resultado, arquivo => File(arquivo.Conteudo, ArquivoExportado.TipoXlsx, arquivo.Nome));
    }

    /// <summary>Limite de desvio do realizado × previsto da rede (padrão 10%).</summary>
    [HttpGet("api/clientes/{clienteId:int}/realizado-previsto/limite")]
    public async Task<ActionResult<LimiteDesvioDto>> ObterLimite(int clienteId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _financeiros.ObterLimiteAsync(clienteId, cancelamento));
    }

    /// <summary>Muda o limite de desvio (1% a 100%): Admin e Gestor da rede.</summary>
    [HttpPut("api/clientes/{clienteId:int}/realizado-previsto/limite")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<LimiteDesvioDto>> AlterarLimite(int clienteId, LimiteDesvioDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _financeiros.AlterarLimiteAsync(clienteId, dados, cancelamento));
    }

    // Rede do usuário, cliente final dele (outro = 403) e, com empresaId, empresa do cliente final dele (outra = 403).
    // Empresa de outra rede responde 404 no serviço
    private async Task<ActionResult?> ConferirRecorteAsync(int clienteId, int? empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        if (!escopo.Sucesso)
        {
            return Erro(escopo);
        }
        if (empresaId.HasValue)
        {
            bool noEscopo = await _escopo.EmpresaNoEscopoAsync(User, empresaId.Value, cancelamento);
            if (!noEscopo)
            {
                return Forbid();
            }
        }
        return null;
    }

    private async Task<int?> EscopoAsync(int clienteId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        return escopo.Valor;
    }
}
