using Microsoft.EntityFrameworkCore;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Contas;

/// <summary>
/// Em quais empresas o fluxo de caixa (contas a receber) está ligado. Na rede comum vale a escolha da
/// rede; no BPO, cada cliente final pode ter a própria (nulo = a do BPO).
/// </summary>
public class FluxoCaixaDasEmpresas
{
    private bool _daRede;
    private Dictionary<int, bool> _dosClientesFinais = new Dictionary<int, bool>();

    public static async Task<FluxoCaixaDasEmpresas> DaRedeAsync(IQueryable<Cliente> clientes, int clienteId, CancellationToken cancelamento)
    {
        var fluxo = new FluxoCaixaDasEmpresas();
        var rede = await clientes
            .Where(c => c.Id == clienteId)
            .Select(c => new { c.MostrarFluxoCaixa, c.EhBpo })
            .FirstOrDefaultAsync(cancelamento);
        if (rede == null)
        {
            return fluxo;
        }
        fluxo._daRede = rede.MostrarFluxoCaixa;
        if (rede.EhBpo)
        {
            var proprias = await clientes
                .Where(c => c.Id == clienteId)
                .SelectMany(c => c.ClientesFinais)
                .Where(f => f.MostrarFluxoCaixa != null)
                .Select(f => new { f.Id, Ativo = f.MostrarFluxoCaixa!.Value })
                .ToListAsync(cancelamento);
            fluxo._dosClientesFinais = proprias.ToDictionary(p => p.Id, p => p.Ativo);
        }
        return fluxo;
    }

    /// <summary>Do cliente final (nulo ou 0 = o que não tem cliente final: a escolha da rede).</summary>
    public bool Ligado(int? clienteFinalId)
    {
        bool propria;
        if (clienteFinalId.HasValue && _dosClientesFinais.TryGetValue(clienteFinalId.Value, out propria))
        {
            return propria;
        }
        return _daRede;
    }

    /// <summary>As empresas com o fluxo ligado.</summary>
    public List<int> Empresas(IEnumerable<Empresa> empresas)
    {
        return empresas.Where(e => Ligado(e.ClienteFinalId)).Select(e => e.Id).ToList();
    }

    /// <summary>
    /// O recorte mostra o fluxo: o do cliente final pedido ou, sem filtro, se está ligado para o BPO ou
    /// para algum cliente final.
    /// </summary>
    public bool Mostra(int? clienteFinalId)
    {
        if (clienteFinalId.HasValue)
        {
            return Ligado(clienteFinalId);
        }
        return _daRede || _dosClientesFinais.Values.Any(ativo => ativo);
    }
}
