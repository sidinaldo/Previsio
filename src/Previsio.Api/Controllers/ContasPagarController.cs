using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Contas;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Comum;
using Previsio.Api.Autenticacao;

namespace Previsio.Api.Controllers;

/// <summary>
/// Tela "Contas a pagar": as contas que a sincronização trouxe do Bling.
/// </summary>
[ApiController]
public class ContasPagarController : PrevisioControllerBase
{
    private readonly ContasPagarService _contas;
    private readonly EscopoClienteFinalService _escopo;

    public ContasPagarController(ContasPagarService contas, EscopoClienteFinalService escopo)
    {
        _contas = contas;
        _escopo = escopo;
    }

    /// <summary>
    /// Filtros: empresa, vencimento de/até, situação (Abertas, Vencidas, Pagas, Canceladas, Todas),
    /// origem (Previsio ou Bling), busca por fornecedor, NF ou empresa, categoria e forma de pagamento
    /// (grupo, precisa-pagar ou sai-sozinho).
    /// </summary>
    [HttpGet("api/clientes/{clienteId:int}/contas-pagar")]
    [PermiteClienteFinal]
    public async Task<ActionResult<PaginaContasPagarDto>> Listar(
        int clienteId,
        [FromQuery] int? empresaId,
        [FromQuery] DateTime? de,
        [FromQuery] DateTime? ate,
        [FromQuery] string? situacao,
        [FromQuery] string? origem,
        [FromQuery] string? busca,
        [FromQuery] string? ordem,
        [FromQuery] string? categoria,
        [FromQuery] string? forma,
        [FromQuery] int pagina,
        [FromQuery] int? tamanho,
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
        FiltroContas filtro = Filtro(empresaId, de, ate, situacao, origem, busca, ordem, categoria, forma);
        filtro.ClienteFinalId = escopo.Valor;
        return Responder(await _contas.ListarAsync(clienteId, filtro, pagina, tamanho, cancelamento));
    }

    public static FiltroContas Filtro(
        int? empresaId, DateTime? de, DateTime? ate, string? situacao, string? origem, string? busca, string? ordem,
        string? categoria = null, string? forma = null)
    {
        var filtro = new FiltroContas();
        filtro.EmpresaId = empresaId;
        filtro.De = de;
        filtro.Ate = ate;
        filtro.Situacao = situacao;
        filtro.Origem = origem;
        filtro.Busca = busca;
        filtro.Ordem = ordem;
        filtro.Categoria = categoria;
        filtro.Forma = forma;
        return filtro;
    }
}
