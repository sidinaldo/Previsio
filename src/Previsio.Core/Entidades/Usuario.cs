namespace Previsio.Core.Entidades;

/// <summary>
/// Pessoa que acessa a API. O administrador (equipe do Previsio) não tem cliente
/// e enxerga todos; o usuário de cliente só enxerga os dados do próprio cliente.
/// </summary>
public class Usuario
{
    public int Id { get; set; }

    // Nulo para administradores, obrigatório para usuários de cliente
    public int? ClienteId { get; set; }
    public Cliente? Cliente { get; set; }

    // Só na rede BPO: usuário de um cliente final, que só consulta as empresas desse cliente final.
    // Nulo para o usuário do próprio BPO (e de qualquer rede comum)
    public int? ClienteFinalId { get; set; }
    public ClienteFinal? ClienteFinal { get; set; }

    // Só para a equipe do BPO (perfil Cliente): ligado, a pessoa só vê os clientes finais da carteira.
    // Desligado (padrão), vê todos
    public bool SoCarteira { get; set; }
    public List<ClienteDaCarteira> Carteira { get; set; } = new List<ClienteDaCarteira>();

    /// <summary>
    /// A pessoa da equipe do BPO pode ver este cliente final? Nulo = o que não tem cliente final, só para
    /// quem vê todos. Precisa da Carteira carregada: sem ela, quem é restrito não vê nada.
    /// </summary>
    public bool VeClienteFinal(int? clienteFinalId)
    {
        if (!SoCarteira)
        {
            return true;
        }
        return clienteFinalId.HasValue && Carteira.Any(c => c.ClienteFinalId == clienteFinalId.Value);
    }

    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    public PerfilUsuario Perfil { get; set; } = PerfilUsuario.Cliente;

    // Vai dentro do token. Trocar o valor invalida todos os tokens já emitidos
    // (troca de senha, desativação).
    public string CarimboSeguranca { get; set; } = Guid.NewGuid().ToString("N");

    // "Esqueci minha senha": hash (SHA-256) do token enviado por e-mail e até quando ele vale.
    // O token em si nunca é gravado; um pedido novo substitui o anterior.
    public string? RedefinicaoSenhaHash { get; set; }
    public DateTime? RedefinicaoSenhaExpiraEm { get; set; }

    // Quando abriu o sininho pela última vez: avisos criados depois disso contam como novos
    public DateTime? AvisosVistosEm { get; set; }

    // WhatsApp para os alertas: número (55 + DDD + número, só dígitos) e o consentimento do próprio
    // usuário. Sem os dois, ele não recebe nada por WhatsApp (o e-mail segue igual).
    public string? WhatsAppTelefone { get; set; }
    public bool WhatsAppOptIn { get; set; }
    public DateTime? WhatsAppOptInEm { get; set; }

    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
    public DateTime? UltimoAcessoEm { get; set; }
}
