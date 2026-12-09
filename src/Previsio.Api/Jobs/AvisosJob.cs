using Hangfire;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Comum;
using Previsio.Core.Abstracoes;

namespace Previsio.Api.Jobs;

/// <summary>
/// Roda depois da leitura de e-mails e do lançamento: atualiza os avisos e manda o e-mail dos novos.
/// </summary>
public class AvisosJob
{
    private readonly ExecutorPorRede _redes;
    private readonly AvisosService _avisos;
    private readonly IEscopoDados _escopo;

    public AvisosJob(ExecutorPorRede redes, AvisosService avisos, IEscopoDados escopo)
    {
        _redes = redes;
        _avisos = avisos;
        _escopo = escopo;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 120)]
    public async Task ExecutarAsync(CancellationToken cancelamento)
    {
        // Atualizar: uma rede por vez, cada uma no escopo dela
        await _redes.ParaCadaRedeAsync<AvisosService>("avisos", (s, c) => s.AtualizarAsync(null, c), cancelamento);

        // O e-mail dos avisos novos junta as redes para o admin da Soft.IO (que vê todas); cada usuário
        // de rede continua recebendo só os da rede dele (AvisosService.VisiveisPara). Por isso, sistema.
        using (_escopo.UsarSistema())
        {
            await _avisos.EnviarNovosAsync(cancelamento);
        }
    }
}
