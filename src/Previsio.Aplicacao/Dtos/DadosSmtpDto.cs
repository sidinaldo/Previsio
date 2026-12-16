namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// E-mail de saída digitado na tela (salvar ou testar). Senha vazia mantém a gravada, se o servidor e o
/// usuário não mudaram. Desligar = grava o servidor vazio (o Previsio para de mandar e-mails).
/// </summary>
public class DadosSmtpDto
{
    public string Host { get; set; } = "";
    public int Porta { get; set; } = 587;
    public bool Ssl { get; set; }
    public string Usuario { get; set; } = "";
    public string? Senha { get; set; }
    public string Remetente { get; set; } = "";
    public string NomeRemetente { get; set; } = "";
    public bool Desligar { get; set; }
}
