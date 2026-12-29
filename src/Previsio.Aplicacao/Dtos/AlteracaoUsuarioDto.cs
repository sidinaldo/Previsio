namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Só os campos preenchidos são alterados.
/// </summary>
public class AlteracaoUsuarioDto
{
    public string? Nome { get; set; }
    public string? Email { get; set; }

    // "Cliente" ou "Gestor" (o usuário continua na mesma rede; Admin não muda de perfil)
    public string? Perfil { get; set; }
    public bool? Ativo { get; set; }

    // Só na rede BPO: muda o cliente final do usuário; 0 = passa a ser usuário do BPO. Derruba as sessões
    public int? ClienteFinalId { get; set; }

    // Só para a equipe do BPO (perfil Cliente): false = vê todos os clientes finais; true = só os da
    // Carteira (a lista enviada troca a anterior). A mudança da lista vale na próxima chamada
    public bool? SoCarteira { get; set; }
    public List<int>? Carteira { get; set; }

    // Redefine a senha (ex.: usuário esqueceu). Derruba as sessões abertas dele.
    public string? NovaSenha { get; set; }
}
