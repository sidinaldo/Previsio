using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.WhatsApp;

/// <summary>
/// Quem recebe os alertas por WhatsApp de uma rede: usuários ativos da própria rede, que não são
/// administradores, com telefone cadastrado e o consentimento (opt-in) dado por eles mesmos.
/// Na rede BPO, só os usuários do próprio BPO: a mensagem traz a rede toda, e o usuário de um
/// cliente final só pode ver os dados dele (por enquanto ele recebe só por e-mail).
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
}
