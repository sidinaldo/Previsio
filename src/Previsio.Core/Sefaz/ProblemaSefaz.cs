namespace Previsio.Core.Sefaz;

/// <summary>
/// O que impediu a última busca completa na SEFAZ de uma empresa (Empresa.SefazProblema).
/// Sem conexão e SEFAZ fora do ar ficam de fora: passam sozinhos na próxima busca.
/// </summary>
public static class ProblemaSefaz
{
    public const string SemUf = "SemUf";
    public const string CertificadoNaoAbre = "CertificadoNaoAbre";
    public const string CertificadoVencido = "CertificadoVencido";
    public const string Recusada = "Recusada";
    public const string Pausada = "Pausada";
    public const string SemConexao = "SemConexao";

    /// <summary>Precisa de alguém (abre aviso): tudo menos a falta de conexão.</summary>
    public static bool PedeAcao(string? problema)
    {
        if (problema == null)
        {
            return false;
        }
        return problema != SemConexao;
    }
}
