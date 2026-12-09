using System.Security.Cryptography;

namespace Previsio.Aplicacao.LeituraEmail;

/// <summary>
/// Código aleatório do endereço de encaminhamento da rede (notas+&lt;código&gt;@...): 10 caracteres
/// minúsculos, sem os que se confundem (0, o, 1, l). Não dá para adivinhar o de outra rede.
/// </summary>
public static class CodigoEncaminhamento
{
    public const string Alfabeto = "abcdefghijkmnpqrstuvwxyz23456789";
    public const int Tamanho = 10;

    public static string Gerar()
    {
        var caracteres = new char[Tamanho];
        for (int i = 0; i < Tamanho; i++)
        {
            caracteres[i] = Alfabeto[RandomNumberGenerator.GetInt32(Alfabeto.Length)];
        }
        return new string(caracteres);
    }

    public static bool Valido(string? codigo)
    {
        if (codigo == null || codigo.Length != Tamanho)
        {
            return false;
        }
        foreach (char caractere in codigo)
        {
            if (Alfabeto.IndexOf(caractere) < 0)
            {
                return false;
            }
        }
        return true;
    }
}
