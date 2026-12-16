namespace Previsio.Aplicacao.Abstracoes;

/// <summary>
/// Lê um e-mail bruto (MIME, como chegou ao servidor de e-mail) no formato da Aplicacao: é como o Email
/// Worker do Cloudflare entrega os e-mails da caixa do Previsio (implementado na Infra com o MimeKit).
/// </summary>
public interface ILeitorEmailBruto
{
    /// <summary>Nulo quando o conteúdo não é um e-mail.</summary>
    Task<EmailRecebido?> LerAsync(Stream conteudo, CancellationToken cancelamento);
}
