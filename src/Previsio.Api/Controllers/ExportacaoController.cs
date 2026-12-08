using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Bpo;
using Previsio.Api.Autenticacao;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Contas;
using Previsio.Aplicacao.Exportacao;
using Previsio.Aplicacao.Autenticacao;

namespace Previsio.Api.Controllers;

/// <summary>
/// Planilhas Excel das listas do cliente. Os filtros são os mesmos das telas.
/// </summary>
[ApiController]
[PermiteClienteFinal]
public class ExportacaoController : PrevisioControllerBase
{
    private readonly ExportacaoService _exportacao;
    private readonly EscopoClienteFinalService _escopo;

    public ExportacaoController(ExportacaoService exportacao, EscopoClienteFinalService escopo)
    {
        _exportacao = exportacao;
        _escopo = escopo;
    }

    /// <summary>
    /// Notas recebidas (ou pendentes, com situacao=Pendentes), uma linha por parcela.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/notas/exportar")]
    public async Task<IActionResult> Notas(
        int clienteId,
        [FromQuery] int? empresaId,
        [FromQuery] string? situacao,
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        [FromQuery] string? busca,
        [FromQuery] string? ordem,
        [FromQuery] int? clienteFinalId,
        CancellationToken cancelamento)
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
        Resultado<ArquivoExportado> resultado = await _exportacao.NotasAsync(
            clienteId, empresaId, situacao, de, ate, busca, ordem, escopo.Valor, cancelamento);
        return Responder(resultado, arquivo => File(arquivo.Conteudo, ArquivoExportado.TipoXlsx, arquivo.Nome));
    }

    /// <summary>
    /// Contas a pagar. Com "dias": as em aberto dos próximos N dias (as do painel).
    /// Sem "dias": os mesmos filtros da tela Contas a pagar.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/contas-pagar/exportar")]
    public async Task<IActionResult> ContasPagar(
        int clienteId,
        [FromQuery] int? dias,
        [FromQuery] int? empresaId,
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        [FromQuery] string? situacao,
        [FromQuery] string? origem,
        [FromQuery] string? busca,
        [FromQuery] string? ordem,
        [FromQuery] string? categoria,
        [FromQuery] string? forma,
        [FromQuery] int? clienteFinalId,
        CancellationToken cancelamento)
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
        Resultado<ArquivoExportado> resultado;
        if (dias.HasValue)
        {
            resultado = await _exportacao.ContasPagarAsync(clienteId, dias.Value, empresaId, escopo.Valor, cancelamento);
        }
        else
        {
            FiltroContas filtro = ContasPagarController.Filtro(empresaId, de, ate, situacao, origem, busca, ordem, categoria, forma);
            filtro.ClienteFinalId = escopo.Valor;
            resultado = await _exportacao.ContasPagarAsync(clienteId, filtro, cancelamento);
        }
        return Responder(resultado, arquivo => File(arquivo.Conteudo, ArquivoExportado.TipoXlsx, arquivo.Nome));
    }

    /// <summary>
    /// Contas a receber, com os mesmos filtros da tela Contas a receber.
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/contas-receber/exportar")]
    public async Task<IActionResult> ContasReceber(
        int clienteId,
        [FromQuery] int? empresaId,
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        [FromQuery] string? situacao,
        [FromQuery] string? busca,
        [FromQuery] string? ordem,
        [FromQuery] int? clienteFinalId,
        CancellationToken cancelamento)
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
        FiltroContasReceber filtro = ContasReceberController.Filtro(empresaId, de, ate, situacao, busca, ordem);
        filtro.ClienteFinalId = escopo.Valor;
        Resultado<ArquivoExportado> resultado = await _exportacao.ContasReceberAsync(clienteId, filtro, cancelamento);
        return Responder(resultado, arquivo => File(arquivo.Conteudo, ArquivoExportado.TipoXlsx, arquivo.Nome));
    }
}
