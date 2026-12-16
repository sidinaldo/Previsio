using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Previsio.Aplicacao.Abstracoes;

namespace Previsio.Infra.Email;

/// <summary>
/// Envio pelo servidor SMTP configurado em "Smtp" (tela "Configurações do SaaS", ou o appsettings
/// enquanto a tela nunca foi salva), com o MailKit. A configuração é lida a cada envio.
/// </summary>
public class EnvioEmailSmtp : IEnvioEmail
{
    public const int TempoLimiteMilissegundos = 20000;

    private readonly IOptionsMonitor<SmtpOptions> _opcoes;

    public EnvioEmailSmtp(IOptionsMonitor<SmtpOptions> opcoes)
    {
        _opcoes = opcoes;
    }

    public bool Configurado
    {
        get { return _opcoes.CurrentValue.Configurado; }
    }

    public async Task EnviarAsync(MensagemEmail mensagem, CancellationToken cancelamento)
    {
        SmtpOptions opcoes = _opcoes.CurrentValue;
        if (!opcoes.Configurado)
        {
            throw new InvalidOperationException("Envio de e-mail não configurado: preencha o e-mail de saída em Administração › Configurações do SaaS.");
        }
        await EnviarPorAsync(opcoes, mensagem, cancelamento);
    }

    /// <summary>Monta e envia a mensagem pelo servidor informado (também usado pelo teste da tela).</summary>
    public static async Task EnviarPorAsync(SmtpOptions opcoes, MensagemEmail mensagem, CancellationToken cancelamento)
    {
        var email = new MimeMessage();
        email.From.Add(new MailboxAddress(opcoes.NomeRemetente, opcoes.Remetente));
        email.To.Add(new MailboxAddress(mensagem.NomePara, mensagem.Para));
        email.Subject = mensagem.Assunto;
        if (mensagem.ResponderPara != "")
        {
            email.ReplyTo.Add(MailboxAddress.Parse(mensagem.ResponderPara));
        }

        var corpo = new BodyBuilder();
        corpo.HtmlBody = mensagem.Html;
        corpo.TextBody = mensagem.Texto;
        email.Body = corpo.ToMessageBody();

        SecureSocketOptions seguranca = SecureSocketOptions.StartTlsWhenAvailable;
        if (opcoes.Ssl)
        {
            seguranca = SecureSocketOptions.SslOnConnect;
        }

        using var smtp = new SmtpClient();
        smtp.Timeout = TempoLimiteMilissegundos;
        await smtp.ConnectAsync(opcoes.Host, opcoes.Porta, seguranca, cancelamento);
        if (opcoes.Usuario != "")
        {
            await smtp.AuthenticateAsync(opcoes.Usuario, opcoes.Senha, cancelamento);
        }
        await smtp.SendAsync(email, cancelamento);
        await smtp.DisconnectAsync(true, cancelamento);
    }
}
