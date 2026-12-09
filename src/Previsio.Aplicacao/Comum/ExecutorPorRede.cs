using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Comum;

/// <summary>
/// Roda um job rede por rede: descobre as redes em modo sistema (só os ids) e executa o serviço num
/// escopo de injeção novo para cada uma, com o filtro de dados na rede dela. Assim nenhuma consulta do
/// job enxerga outra rede. Erro numa rede não impede as próximas; no fim o primeiro erro sobe, para o
/// Hangfire registrar a falha como antes.
/// </summary>
public class ExecutorPorRede
{
    private readonly IServiceScopeFactory _fabrica;
    private readonly IRepositorio<Cliente> _clientes;
    private readonly IEscopoDados _escopo;
    private readonly ILogger<ExecutorPorRede> _logger;

    public ExecutorPorRede(
        IServiceScopeFactory fabrica, IRepositorio<Cliente> clientes, IEscopoDados escopo, ILogger<ExecutorPorRede> logger)
    {
        _fabrica = fabrica;
        _clientes = clientes;
        _escopo = escopo;
        _logger = logger;
    }

    /// <summary>Todas as redes, uma por vez, em ordem de id. Devolve quantas foram processadas.</summary>
    public async Task<int> ParaCadaRedeAsync<TServico>(
        string job, Func<TServico, CancellationToken, Task> acao, CancellationToken cancelamento) where TServico : notnull
    {
        List<int> redes;
        using (_escopo.UsarSistema())
        {
            redes = await _clientes.ConsultarSomenteLeitura().OrderBy(c => c.Id).Select(c => c.Id).ToListAsync(cancelamento);
        }

        Exception? primeiroErro = null;
        foreach (int rede in redes)
        {
            try
            {
                await NaRedeAsync(rede, acao, cancelamento);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception erro)
            {
                _logger.LogError(erro, "Job {Job}: erro na rede {ClienteId}; seguindo para as próximas", job, rede);
                if (primeiroErro == null)
                {
                    primeiroErro = erro;
                }
            }
        }
        if (primeiroErro != null)
        {
            ExceptionDispatchInfo.Capture(primeiroErro).Throw();
        }
        return redes.Count;
    }

    /// <summary>Uma rede só, num escopo de injeção novo com o filtro nela.</summary>
    public async Task NaRedeAsync<TServico>(int clienteId, Func<TServico, CancellationToken, Task> acao, CancellationToken cancelamento)
        where TServico : notnull
    {
        await using AsyncServiceScope escopoDaRede = _fabrica.CreateAsyncScope();
        IEscopoDados dados = escopoDaRede.ServiceProvider.GetRequiredService<IEscopoDados>();
        using (dados.UsarRede(clienteId))
        {
            TServico servico = escopoDaRede.ServiceProvider.GetRequiredService<TServico>();
            await acao(servico, cancelamento);
        }
    }

    /// <summary>A rede dona de um registro (ex.: a nota que o job vai lançar), lida em modo sistema.</summary>
    public async Task<int?> RedeDeAsync<TEntidade>(
        IRepositorio<TEntidade> repositorio, System.Linq.Expressions.Expression<Func<TEntidade, bool>> condicao,
        System.Linq.Expressions.Expression<Func<TEntidade, int>> rede, CancellationToken cancelamento) where TEntidade : class
    {
        using (_escopo.UsarSistema())
        {
            List<int> encontradas = await repositorio.ConsultarSomenteLeitura().Where(condicao).Select(rede).Take(1).ToListAsync(cancelamento);
            if (encontradas.Count == 0)
            {
                return null;
            }
            return encontradas[0];
        }
    }
}
