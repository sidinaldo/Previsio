namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Caixa do Previsio digitada na tela (salvar ou testar). Endereço, servidor e usuário vazios desligam a
/// caixa. Servidor e usuário vazios com o endereço preenchido = sem leitura IMAP (só o Email Worker).
/// Senha vazia mantém a gravada, se a caixa (servidor e usuário) não mudou; token vazio mantém o gravado.
/// </summary>
public class DadosCaixaPrevisioDto
{
    public string Endereco { get; set; } = "";
    public string Host { get; set; } = "";
    public int Porta { get; set; } = 993;
    public bool Ssl { get; set; } = true;
    public string Usuario { get; set; } = "";
    public string? Senha { get; set; }
    // Token do Email Worker (Cloudflare); vazio mantém o gravado
    public string? TokenEntrada { get; set; }
    // Apaga o token gravado: o Email Worker deixa de entregar
    public bool RemoverTokenEntrada { get; set; }
}
