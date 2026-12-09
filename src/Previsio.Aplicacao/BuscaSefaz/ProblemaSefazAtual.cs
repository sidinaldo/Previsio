namespace Previsio.Aplicacao.BuscaSefaz;

/// <summary>O que impede a busca na SEFAZ de uma empresa agora, com a ação para corrigir.</summary>
public class ProblemaSefazAtual
{
    public string Codigo { get; set; } = "";
    public string Mensagem { get; set; } = "";
}
