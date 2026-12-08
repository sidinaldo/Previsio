namespace Previsio.Core.Entidades;

/// <summary>
/// Quem recebe o alerta de vencimentos e o resumo semanal de um cliente final do BPO.
/// </summary>
public enum DestinoAlertasBpo
{
    // Só os usuários do BPO (o padrão: igual a antes do modo BPO)
    Bpo = 0,

    // Só os usuários do cliente final
    ClienteFinal = 1,

    // Os dois
    Ambos = 2
}
