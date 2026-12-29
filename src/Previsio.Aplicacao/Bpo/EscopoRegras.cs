using Microsoft.EntityFrameworkCore;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Bpo;

/// <summary>
/// Regras e padrões de lançamento (categoria e forma de pagamento) da rede toda ou de um cliente final do BPO.
/// </summary>
public static class EscopoRegras
{
    /// <summary>Nulo = as gerais da rede. Com id, o cliente final precisa ser desta rede e ela estar no modo BPO.</summary>
    public static async Task<bool> ExisteAsync(
        IQueryable<Cliente> clientes, int clienteId, int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!clienteFinalId.HasValue)
        {
            return true;
        }
        int id = clienteFinalId.Value;
        return await DaRede(clientes, clienteId).AnyAsync(f => f.Id == id, cancelamento);
    }

    /// <summary>Os clientes finais da rede; nenhum se ela não está no modo BPO.</summary>
    public static IQueryable<ClienteFinal> DaRede(IQueryable<Cliente> clientes, int clienteId)
    {
        return clientes.Where(c => c.Id == clienteId && c.EhBpo).SelectMany(c => c.ClientesFinais);
    }
}
