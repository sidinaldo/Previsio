namespace Previsio.Core.WhatsApp;

/// <summary>
/// Telefone de WhatsApp no formato que o provedor usa: 55 + DDD + número, só dígitos.
/// </summary>
public static class TelefoneWhatsApp
{
    public const string MensagemInvalido = "Informe o celular com DDD, por exemplo (84) 99999-0000.";

    /// <summary>
    /// Aceita o número com ou sem o 55 e com qualquer pontuação. Nulo quando não é um telefone do Brasil.
    /// </summary>
    public static string? Normalizar(string? texto)
    {
        if (texto == null)
        {
            return null;
        }
        string digitos = new string(texto.Where(char.IsDigit).ToArray());
        if (digitos.Length == 10 || digitos.Length == 11)
        {
            digitos = "55" + digitos;
        }
        if ((digitos.Length == 12 || digitos.Length == 13) && digitos.StartsWith("55"))
        {
            // DDD vai de 11 a 99: nenhum começa com 0
            if (digitos[2] == '0')
            {
                return null;
            }
            return digitos;
        }
        return null;
    }

    /// <summary>
    /// Para mostrar e registrar sem expor o número inteiro: 55 84 *****-0000.
    /// </summary>
    public static string Mascarar(string telefone)
    {
        if (telefone.Length < 8)
        {
            return "****";
        }
        return telefone.Substring(0, 2) + " " + telefone.Substring(2, 2) + " *****-" + telefone.Substring(telefone.Length - 4);
    }
}
