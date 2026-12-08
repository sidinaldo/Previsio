using System.Globalization;
using System.Security.Claims;

namespace Previsio.Aplicacao.Autenticacao;

/// <summary>
/// Lê do token quem está chamando a API e o que essa pessoa pode acessar.
/// </summary>
public static class UsuarioLogado
{
    public static bool EhAdmin(this ClaimsPrincipal usuario)
    {
        return usuario.IsInRole(Perfis.Admin);
    }

    public static int? UsuarioId(this ClaimsPrincipal usuario)
    {
        return LerInteiro(usuario, ClaimsPrevisio.UsuarioId);
    }

    /// <summary>
    /// Cliente ao qual o usuário pertence. Nulo para administradores.
    /// </summary>
    public static int? ClienteId(this ClaimsPrincipal usuario)
    {
        return LerInteiro(usuario, ClaimsPrevisio.ClienteId);
    }

    /// <summary>
    /// Cliente final do BPO ao qual o usuário pertence. Nulo para o usuário do BPO, de rede comum e o admin.
    /// </summary>
    public static int? ClienteFinalId(this ClaimsPrincipal usuario)
    {
        return LerInteiro(usuario, ClaimsPrevisio.ClienteFinalId);
    }

    /// <summary>
    /// Usuário de um cliente final de BPO: só consulta as empresas do cliente final dele.
    /// </summary>
    public static bool EhDeClienteFinal(this ClaimsPrincipal usuario)
    {
        return usuario.ClienteFinalId().HasValue;
    }

    /// <summary>
    /// Administrador acessa qualquer cliente; os demais, só o próprio.
    /// </summary>
    public static bool PodeAcessarCliente(this ClaimsPrincipal usuario, int clienteId)
    {
        if (usuario.EhAdmin())
        {
            return true;
        }

        int? proprioCliente = usuario.ClienteId();
        return proprioCliente.HasValue && proprioCliente.Value == clienteId;
    }

    private static int? LerInteiro(ClaimsPrincipal usuario, string tipo)
    {
        string? texto = usuario.FindFirst(tipo)?.Value;
        int valor;
        if (int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out valor))
        {
            return valor;
        }
        return null;
    }
}
