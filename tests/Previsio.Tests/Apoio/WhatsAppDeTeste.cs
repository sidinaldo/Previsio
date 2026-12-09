using Previsio.Aplicacao.Abstracoes;

namespace Previsio.Tests.Apoio;

/// <summary>
/// Provedor de WhatsApp de mentira: guarda as mensagens em vez de mandar e pode simular o provedor
/// fora do ar. Desligado (Configurado = false) é o servidor sem as variáveis de ambiente.
/// </summary>
public class WhatsAppDeTeste : IEnvioWhatsApp
{
    public List<(string Telefone, string Texto)> Enviados { get; } = new List<(string Telefone, string Texto)>();
    public bool Configurado { get; set; } = true;
    public bool Falhar { get; set; }
    public int Chamadas { get; private set; }

    public Task EnviarTextoAsync(string telefone, string texto, CancellationToken cancelamento)
    {
        Chamadas = Chamadas + 1;
        if (Falhar)
        {
            throw new HttpRequestException("Evolution fora do ar");
        }
        Enviados.Add((telefone, texto));
        return Task.CompletedTask;
    }
}
