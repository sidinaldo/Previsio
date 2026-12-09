namespace Previsio.Core.Entidades;

/// <summary>
/// Registro de cada mensagem de WhatsApp do dia: o que foi enviado e o que falhou.
/// Uma linha por usuário, tipo e dia (índice único): é o que garante uma mensagem por dia,
/// e é o log das falhas do provedor, sem travar o e-mail nem a sincronização.
/// </summary>
public class EnvioWhatsApp
{
    public const int MaximoTentativasPorDia = 3;

    public int Id { get; set; }
    public int ClienteId { get; set; }
    public int UsuarioId { get; set; }
    public TipoEnvioWhatsApp Tipo { get; set; }

    // Dia do envio no horário de Brasília (só a data)
    public DateTime Dia { get; set; }

    public SituacaoEnvioWhatsApp Situacao { get; set; }
    public int Tentativas { get; set; }
    public DateTime UltimaTentativaEm { get; set; } = DateTime.UtcNow;

    // Por que falhou (cortado); nulo quando enviou
    public string? Erro { get; set; }
}
