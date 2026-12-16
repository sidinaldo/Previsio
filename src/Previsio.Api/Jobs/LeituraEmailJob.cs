using Hangfire;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.LeituraEmail;

namespace Previsio.Api.Jobs;

/// <summary>
/// Job do Hangfire que lê os e-mails (a cada 10 minutos): a caixa única do Previsio, para onde os
/// clientes encaminham as notas, e as caixas LEGADAS por IMAP de quem já tinha configurado.
/// A regra fica no CaixaPrevisioService e no LeituraEmailService.
/// </summary>
public class LeituraEmailJob
{
    private readonly ExecutorPorRede _redes;
    private readonly CaixaPrevisioService _caixaPrevisio;

    public LeituraEmailJob(ExecutorPorRede redes, CaixaPrevisioService caixaPrevisio)
    {
        _redes = redes;
        _caixaPrevisio = caixaPrevisio;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecutarAsync(CancellationToken cancelamento)
    {
        Exception? erroDasCaixasLegadas = null;
        try
        {
            // Caixas legadas: uma rede por vez, cada uma no escopo dela (filtro global por rede)
            await _redes.ParaCadaRedeAsync<LeituraEmailService>("leitura-email", (s, c) => s.LerTodasAsync(c), cancelamento);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception erro)
        {
            // Uma rede com problema não pode impedir a leitura da caixa do Previsio
            erroDasCaixasLegadas = erro;
        }

        // Caixa do Previsio: cada e-mail vai para a rede do código no endereço (desligada sem servidor na
        // seção "Entrada de notas" das Configurações do SaaS)
        await _caixaPrevisio.LerAsync(cancelamento);

        if (erroDasCaixasLegadas != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(erroDasCaixasLegadas).Throw();
        }
    }
}
