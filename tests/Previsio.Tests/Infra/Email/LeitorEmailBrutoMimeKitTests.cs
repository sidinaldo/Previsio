using System.Text;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Infra.Email;
using Xunit;

namespace Previsio.Tests.Infra.Email;

/// <summary>
/// O e-mail bruto que o Email Worker entrega é lido como na leitura IMAP: anexos, remetente e os
/// cabeçalhos de entrega (o X-Original-To que o Worker grava na caixa reserva).
/// </summary>
public class LeitorEmailBrutoMimeKitTests
{
    private static Stream Bruto(string texto)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(texto.Replace("\n", "\r\n")));
    }

    [Fact]
    public async Task Le_remetente_destinatarios_e_o_anexo()
    {
        string texto = """
            X-Original-To: notas+aaaaaaaaaa@previsio.softioconsultoria.com.br
            From: Faturamento Alfa <nf@alfa.com.br>
            To: compras@cliente.com.br
            Subject: NF-e 92001
            Message-ID: <nfe-92001@alfa.com.br>
            MIME-Version: 1.0
            Content-Type: multipart/mixed; boundary="limite"

            --limite
            Content-Type: text/plain; charset=utf-8

            Segue a nota.
            --limite
            Content-Type: application/xml; name="nfe.xml"
            Content-Disposition: attachment; filename="nfe.xml"
            Content-Transfer-Encoding: base64

            PG5mZVByb2M+PC9uZmVQcm9jPg==
            --limite--
            """;

        EmailRecebido? email = await new LeitorEmailBrutoMimeKit().LerAsync(Bruto(texto), CancellationToken.None);

        Assert.NotNull(email);
        Assert.Equal("nf@alfa.com.br", email!.Remetente);
        Assert.Equal("NF-e 92001", email.Assunto);
        Assert.Equal("nfe-92001@alfa.com.br", email.MensagemId);
        Assert.Equal("notas+aaaaaaaaaa@previsio.softioconsultoria.com.br", email.Destinatarios[0]);
        Assert.Contains("compras@cliente.com.br", email.Destinatarios);
        ArquivoDoEmail anexo = Assert.Single(email.Arquivos);
        Assert.Equal("nfe.xml", anexo.Nome);
        Assert.Equal("<nfeProc></nfeProc>", Encoding.UTF8.GetString(anexo.Conteudo));
    }
}
