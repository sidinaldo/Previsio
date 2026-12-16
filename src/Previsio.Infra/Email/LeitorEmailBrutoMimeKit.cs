using MimeKit;
using Previsio.Aplicacao.Abstracoes;

namespace Previsio.Infra.Email;

/// <summary>
/// Lê o e-mail bruto com o MimeKit e converte como a leitura IMAP (mesmos anexos, corpo e destinatários).
/// </summary>
public class LeitorEmailBrutoMimeKit : ILeitorEmailBruto
{
    public async Task<EmailRecebido?> LerAsync(Stream conteudo, CancellationToken cancelamento)
    {
        MimeMessage mensagem;
        try
        {
            mensagem = await MimeMessage.LoadAsync(conteudo, cancelamento);
        }
        catch (FormatException)
        {
            return null;
        }
        return SessaoImapMailKit.Converter(0, mensagem);
    }
}
