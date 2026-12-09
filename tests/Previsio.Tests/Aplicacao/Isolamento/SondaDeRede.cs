using Previsio.Core.Abstracoes;
using Previsio.Data;

namespace Previsio.Tests.Aplicacao.Isolamento;

/// <summary>Serviço de teste para o ExecutorPorRede: anota, em cada execução, o que o banco mostrou.</summary>
public class SondaDeRede
{
    private readonly PrevisioDbContext _db;
    private readonly IEscopoDados _escopo;
    private readonly List<string> _registro;

    public SondaDeRede(PrevisioDbContext db, IEscopoDados escopo, List<string> registro)
    {
        _db = db;
        _escopo = escopo;
        _registro = registro;
    }

    public int? FalharNaRede { get; set; }

    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        List<int> redes = _db.Clientes.Select(c => c.Id).OrderBy(id => id).ToList();
        List<int> empresas = _db.Empresas.Select(e => e.ClienteId).Distinct().ToList();
        List<int> contas = _db.ContasPagar.Select(c => c.Empresa!.ClienteId).Distinct().ToList();
        _registro.Add("escopo " + _escopo.ClienteId + ": redes " + string.Join(",", redes)
            + " empresas " + string.Join(",", empresas) + " contas " + string.Join(",", contas));
        if (FalharNaRede.HasValue && _escopo.ClienteId == FalharNaRede.Value)
        {
            throw new InvalidOperationException("falha de teste na rede " + FalharNaRede.Value);
        }
        return Task.CompletedTask;
    }
}
