namespace Previsio.Aplicacao.Autenticacao;

/// <summary>
/// Nomes das informações gravadas dentro do token.
/// </summary>
public static class ClaimsPrevisio
{
    public const string UsuarioId = "sub";
    public const string Nome = "name";
    public const string Email = "email";
    public const string Perfil = "role";
    public const string ClienteId = "cliente_id";
    // Só para o usuário de um cliente final de BPO
    public const string ClienteFinalId = "cliente_final_id";
    // Só na requisição (nunca no token): equipe do BPO restrita à carteira. O valor é a lista de clientes
    // finais, lida do banco a cada chamada, para a mudança do gestor valer na hora
    public const string Carteira = "carteira";
    public const string Carimbo = "carimbo";
    public const string IdToken = "jti";
}
