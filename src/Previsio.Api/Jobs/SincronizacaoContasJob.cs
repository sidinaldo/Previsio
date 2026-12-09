using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Sincronizacao;

namespace Previsio.Api.Jobs;

/// <summary>
/// Job do Hangfire que traz as contas a pagar do Bling. A regra fica no SincronizacaoContasService.
/// </summary>
public class SincronizacaoContasJob
{
    private readonly ExecutorPorRede _redes;

    public SincronizacaoContasJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<SincronizacaoContasService>("sincronizacao", (s, c) => s.ExecutarAsync(c), cancelamento);
    }

    // Uma rede só (pedida pela tela). Mesmo nome de método: o Hangfire usa a mesma trava, então
    // não roda junto com a sincronização de todas as redes.
    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(int clienteId, CancellationToken cancelamento)
    {
        return _redes.NaRedeAsync<SincronizacaoContasService>(clienteId, (s, c) => s.ExecutarRedeAsync(clienteId, c), cancelamento);
    }
}
