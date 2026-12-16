namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// A caixa única do Previsio (encaminhamento): se está ligada, quando foi lida e o que chegou sem rede.
/// </summary>
public class SaudeCaixaPrevisioDto
{
    // Desligada enquanto a seção "Entrada de notas" das Configurações do SaaS (ou, antes de salvá-la, CaixaPrevisio:*) não tem
    // endereço e um caminho de entrada (IMAP ou Email Worker): as notas chegam pela SEFAZ e pelas caixas legadas
    public bool Configurada { get; set; }
    // A caixa é lida por IMAP (servidor e usuário preenchidos)
    public bool LeImap { get; set; }
    // Há token do Email Worker: o Cloudflare entrega os e-mails direto na API
    public bool RecebePeloWorker { get; set; }
    public DateTime? UltimaEntradaEm { get; set; }
    // Endereço base (notas@...); cada rede usa notas+código@...
    public string Endereco { get; set; } = "";
    public DateTime? UltimaLeituraEm { get; set; }
    public DateTime? UltimaFalhaEm { get; set; }
    public string? UltimoErro { get; set; }
    public bool Falhando { get; set; }
    // E-mails sem código de rede válido no endereço: não viraram nota
    public int EmailsSemCodigo { get; set; }
    public DateTime? UltimoSemCodigoEm { get; set; }
    // E-mails de rede desativada, com o teste encerrado ou bloqueada pela cobrança: não viraram nota
    public int EmailsRedeParada { get; set; }
    public DateTime? UltimoRedeParadaEm { get; set; }
}
