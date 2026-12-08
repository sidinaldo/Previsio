namespace Previsio.Core.Entidades;

/// <summary>
/// Tipo de mensagem de WhatsApp: cada usuário recebe no máximo uma de cada tipo por dia.
/// Guardado como número no banco.
/// </summary>
public enum TipoEnvioWhatsApp
{
    Vencimentos = 1,
    ResumoSemanal = 2
}
