namespace Previsio.Aplicacao.Dtos;

/// <summary>E-mail de saída do Previsio (seção Smtp), sem a senha.</summary>
public class ConfiguracaoSmtpDto : ConfiguracaoSecaoDto
{
    public string Host { get; set; } = "";
    public int Porta { get; set; } = 587;
    // true: SSL desde a conexão (porta 465); false: STARTTLS quando o servidor oferece (porta 587)
    public bool Ssl { get; set; }
    public string Usuario { get; set; } = "";
    public bool SenhaInformada { get; set; }
    public string Remetente { get; set; } = "";
    public string NomeRemetente { get; set; } = "";
}
