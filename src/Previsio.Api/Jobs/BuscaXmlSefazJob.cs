using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.NotasSoPdf;

namespace Previsio.Api.Jobs;

/// <summary>
/// De 5 em 5 minutos: busca na SEFAZ o XML das notas que chegaram só em PDF.
/// </summary>
public class BuscaXmlSefazJob
{
    private readonly ExecutorPorRede _redes;

    public BuscaXmlSefazJob(ExecutorPorRede redes)
    {
        _redes = redes;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 0)]
    public Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Uma rede por vez, cada uma no escopo dela (filtro global por rede)
        return _redes.ParaCadaRedeAsync<BuscaXmlSefazService>("busca-xml-sefaz", (s, c) => s.ProcessarPendentesAsync(c), cancelamento);
    }
}
