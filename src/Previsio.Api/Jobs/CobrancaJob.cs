using Hangfire;
using Previsio.Aplicacao.Cobranca;

namespace Previsio.Api.Jobs;

/// <summary>
/// De hora em hora: bloqueio por cobrança (inadimplência além da tolerância, cancelamento com o período
/// pago encerrado) e desbloqueio de quem voltou a ficar em dia. Não apaga nada.
/// </summary>
public class CobrancaJob
{
    private readonly CobrancaService _cobranca;

    public CobrancaJob(CobrancaService cobranca)
    {
        _cobranca = cobranca;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        return _cobranca.ReavaliarAsync(null, cancelamento);
    }
}
