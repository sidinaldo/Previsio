namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Tela "Caixa do Previsio" (só o admin da Soft.IO): o servidor da caixa única em vigor, sem a senha.
/// </summary>
public class CaixaPrevisioConfiguracaoDto
{
    // Endereço base (notas@...); cada rede encaminha para notas+código@...
    public string Endereco { get; set; } = "";
    public string Host { get; set; } = "";
    public int Porta { get; set; } = 993;
    public bool Ssl { get; set; } = true;
    public string Usuario { get; set; } = "";
    // Só diz se há senha gravada; a senha nunca sai da API
    public bool SenhaInformada { get; set; }
    // Endereço e ao menos um caminho de entrada (leitura IMAP ou Email Worker)
    public bool Configurada { get; set; }
    // Endereço, servidor e usuário preenchidos: a caixa é lida por IMAP pelo job
    public bool LeImap { get; set; }
    // Só diz se há token do Email Worker gravado; o token nunca sai da API
    public bool TokenEntradaInformado { get; set; }
    // Último e-mail entregue pelo Email Worker
    public DateTime? UltimaEntradaEm { get; set; }
    // "Tela" (salva nesta tela), "Servidor" (seção CaixaPrevisio:* da configuração; a tela nunca foi salva)
    // ou "Nenhuma" (desligada nos dois)
    public string Origem { get; set; } = "";
    public DateTime? AlteradaEm { get; set; }
}
