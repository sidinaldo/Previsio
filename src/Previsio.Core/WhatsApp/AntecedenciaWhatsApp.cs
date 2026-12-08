namespace Previsio.Core.WhatsApp;

/// <summary>
/// Antecedência do alerta de vencimentos por WhatsApp: além de hoje e amanhã (o que o e-mail já
/// avisa), a rede pode receber também 3 ou 7 dias antes do vencimento.
/// </summary>
public static class AntecedenciaWhatsApp
{
    public const string MensagemInvalida = "A antecedência do WhatsApp é de 1, 3 ou 7 dias.";

    public static readonly int[] Validas = { 1, 3, 7 };

    public static bool Valida(int dias)
    {
        return Validas.Contains(dias);
    }

    /// <summary>
    /// Os dias, a partir de hoje, cujos vencimentos entram na mensagem de hoje: hoje (0), amanhã (1)
    /// e, com antecedência maior que 1, o dia "antecedência" à frente. Uma conta aparece, então,
    /// N dias antes, 1 dia antes e no dia.
    /// </summary>
    public static List<int> DiasAvisados(int antecedencia)
    {
        var dias = new List<int> { 0, 1 };
        if (antecedencia > 1 && Valida(antecedencia))
        {
            dias.Add(antecedencia);
        }
        return dias;
    }
}
