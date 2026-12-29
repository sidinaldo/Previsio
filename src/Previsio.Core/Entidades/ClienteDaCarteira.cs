namespace Previsio.Core.Entidades;

/// <summary>
/// Um cliente final na carteira de uma pessoa da equipe do BPO. O mesmo cliente final pode estar
/// na carteira de várias pessoas. Só restringe quem tem Usuario.SoCarteira ligado.
/// </summary>
public class ClienteDaCarteira
{
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public int ClienteFinalId { get; set; }
    public ClienteFinal? ClienteFinal { get; set; }
}
