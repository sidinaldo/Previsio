using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Infra.WhatsApp;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Infra.WhatsApp;

/// <summary>
/// O cliente da Evolution com o HTTP de mentira: confere o número, manda o texto e transforma as
/// recusas em EnvioWhatsAppException.
/// </summary>
public class EnvioWhatsAppEvolutionTests
{
    private static readonly WhatsAppOptions Opcoes = new WhatsAppOptions
    {
        BaseUrl = "http://evolution:8080", ApiKey = "chave", Instancia = "previsio"
    };

    private static EnvioWhatsAppEvolution Criar(RespostasFixas respostas, WhatsAppOptions? opcoes = null)
    {
        var http = new HttpClient(respostas) { BaseAddress = new Uri("http://evolution:8080/") };
        return new EnvioWhatsAppEvolution(http, Options.Create(opcoes ?? Opcoes), NullLogger<EnvioWhatsAppEvolution>.Instance);
    }

    [Fact]
    public async Task Manda_para_o_numero_que_a_evolution_reconhece()
    {
        string corpoEnvio = "";
        var respostas = new RespostasFixas(requisicao =>
        {
            if (requisicao.RequestUri!.AbsolutePath.StartsWith("/chat/whatsappNumbers/previsio"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "[{\"exists\":true,\"jid\":\"558499990000@s.whatsapp.net\",\"number\":\"5584999990000\"}]");
            }
            corpoEnvio = requisicao.Content!.ReadAsStringAsync().Result;
            return RespostasFixas.Json(HttpStatusCode.Created, "{\"key\":{\"id\":\"ABC\"}}");
        });

        await Criar(respostas).EnviarTextoAsync("5584999990000", "Bom dia", CancellationToken.None);

        Assert.Equal("POST http://evolution:8080/message/sendText/previsio", respostas.Chamadas[1]);
        // Sem o nono dígito, como a conta existe no WhatsApp
        Assert.Contains("\"number\":\"558499990000\"", corpoEnvio);
        Assert.Contains("\"text\":\"Bom dia\"", corpoEnvio);
    }

    [Fact]
    public async Task Numero_sem_whatsapp_e_recusa_do_provedor_viram_erro_claro()
    {
        var semWhatsApp = new RespostasFixas(_ => RespostasFixas.Json(HttpStatusCode.OK, "[{\"exists\":false,\"jid\":\"\",\"number\":\"5584999990000\"}]"));
        var recusa = new RespostasFixas(requisicao =>
        {
            if (requisicao.RequestUri!.AbsolutePath.StartsWith("/chat/"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "[]");
            }
            return RespostasFixas.Json(HttpStatusCode.InternalServerError, "{\"error\":\"boom\"}");
        });

        EnvioWhatsAppException erro1 = await Assert.ThrowsAsync<EnvioWhatsAppException>(() =>
            Criar(semWhatsApp).EnviarTextoAsync("5584999990000", "x", CancellationToken.None));
        EnvioWhatsAppException erro2 = await Assert.ThrowsAsync<EnvioWhatsAppException>(() =>
            Criar(recusa).EnviarTextoAsync("5584999990000", "x", CancellationToken.None));

        Assert.Equal(EnvioWhatsAppEvolution.MensagemSemWhatsApp, erro1.Message);
        Assert.Contains("erro 500", erro2.Message);
        // A conferência veio vazia: manda para o número como está
        Assert.Equal(2, recusa.Chamadas.Count);
    }

    [Fact]
    public async Task Sem_resposta_vira_erro_e_sem_configuracao_nao_chama_nada()
    {
        var foraDoAr = new RespostasFixas(_ => throw new HttpRequestException("conexão recusada"));
        var naoChamar = new RespostasFixas(_ => RespostasFixas.Json(HttpStatusCode.OK, "[]"));

        EnvioWhatsAppException erro = await Assert.ThrowsAsync<EnvioWhatsAppException>(() =>
            Criar(foraDoAr).EnviarTextoAsync("5584999990000", "x", CancellationToken.None));
        EnvioWhatsAppEvolution semToken = Criar(naoChamar, new WhatsAppOptions { BaseUrl = "http://evolution:8080", Instancia = "previsio" });
        await Assert.ThrowsAsync<EnvioWhatsAppException>(() => semToken.EnviarTextoAsync("5584999990000", "x", CancellationToken.None));

        Assert.Equal(EnvioWhatsAppEvolution.MensagemSemResposta, erro.Message);
        Assert.False(semToken.Configurado);
        Assert.Empty(naoChamar.Chamadas);
    }
}
