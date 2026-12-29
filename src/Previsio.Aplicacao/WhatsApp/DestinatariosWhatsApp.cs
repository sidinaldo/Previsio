using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.WhatsApp;

/// <summary>
/// Quem recebe os alertas por WhatsApp de uma rede: usuários ativos da própria rede, que não são
/// administradores, com telefone cadastrado e o consentimento (opt-in) dado por eles mesmos.
/// Na rede BPO, "Da" traz só a equipe do BPO, que recebe a mensagem da rede; os usuários de um cliente
/// final vêm de "DoClienteFinal" e recebem uma mensagem só com os dados dele.
/// </summary>
public static class DestinatariosWhatsApp
{
    public static IQueryable<Usuario> Da(IQueryable<Usuario> usuarios, int clienteId)
    {
        return usuarios.Where(u => u.Ativo
            && u.Perfil != PerfilUsuario.Admin
            && u.ClienteId == clienteId
            && u.ClienteFinalId == null
            && u.WhatsAppOptIn
            && u.WhatsAppTelefone != null
            && u.WhatsAppTelefone != "");
    }

    public static IQueryable<Usuario> DoClienteFinal(IQueryable<Usuario> usuarios, int clienteId, int clienteFinalId)
    {
        return usuarios.Where(u => u.Ativo
            && u.Perfil != PerfilUsuario.Admin
            && u.ClienteId == clienteId
            && u.ClienteFinalId == clienteFinalId
            && u.WhatsAppOptIn
            && u.WhatsAppTelefone != null
            && u.WhatsAppTelefone != "");
    }
}
