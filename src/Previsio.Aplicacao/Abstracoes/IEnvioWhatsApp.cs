namespace Previsio.Aplicacao.Abstracoes;

/// <summary>
/// Envia mensagens de texto pelo WhatsApp do Previsio (hoje, a Evolution API). Lança exceção quando o
/// provedor recusa, não responde ou o número não tem WhatsApp. Quem chama registra a falha e segue.
/// </summary>
public interface IEnvioWhatsApp
{
    // Endereço, token e instância (o número remetente) definidos (Configurações do SaaS ou variáveis de ambiente)
    bool Configurado { get; }

    /// <summary>
    /// telefone: 55 + DDD + número, só dígitos.
    /// </summary>
    Task EnviarTextoAsync(string telefone, string texto, CancellationToken cancelamento);
}
