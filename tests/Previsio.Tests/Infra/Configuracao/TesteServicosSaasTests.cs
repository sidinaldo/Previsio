using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Dtos;
using Previsio.Infra.Configuracao;
using Previsio.Infra.Email;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Infra.Configuracao;

/// <summary>
/// Os testes da tela "Configurações do SaaS" com o HTTP de mentira (Asaas e Evolution), e a camada de
/// configuração que a tela preenche.
/// </summary>
public class TesteServicosSaasTests
{
    private static TesteServicosSaas Criar(RespostasFixas respostas)
    {
        return new TesteServicosSaas(new HttpClient(respostas), NullLogger<TesteServicosSaas>.Instance);
    }

    // ---------- Asaas ----------

    [Fact]
    public async Task Asaas_aceita_a_chave_com_consulta_so_leitura()
    {
        string chave = "";
        string agente = "";
        var respostas = new RespostasFixas(requisicao =>
        {
            chave = string.Join("", requisicao.Headers.GetValues("access_token"));
            agente = requisicao.Headers.UserAgent.ToString();
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[],\"totalCount\":0}");
        });

        ResultadoTesteEmailDto resultado = await Criar(respostas).TestarAsaasAsync("https://api-sandbox.asaas.com/", "$aact_teste", CancellationToken.None);

        Assert.True(resultado.Conectou);
        Assert.Contains("sandbox", resultado.Mensagem);
        Assert.Equal("GET https://api-sandbox.asaas.com/v3/customers?limit=1", Assert.Single(respostas.Chamadas));
        Assert.Equal("$aact_teste", chave);
        // O Asaas recusa requisição sem User-Agent
        Assert.Equal("Previsio", agente);
    }

    [Fact]
    public async Task Asaas_que_recusa_a_chave_vira_frase_para_a_tela()
    {
        var respostas = new RespostasFixas(_ => RespostasFixas.Json(HttpStatusCode.Unauthorized, "{\"errors\":[]}"));

        ResultadoTesteEmailDto resultado = await Criar(respostas).TestarAsaasAsync("https://api.asaas.com", "$aact_errada", CancellationToken.None);

        Assert.False(resultado.Conectou);
        Assert.Contains("recusou a chave", resultado.Mensagem);
        Assert.Contains("produção", resultado.Mensagem);
    }

    [Fact]
    public async Task Asaas_fora_do_ar_nao_estoura()
    {
        var respostas = new RespostasFixas(_ => throw new HttpRequestException("sem rede"));

        ResultadoTesteEmailDto resultado = await Criar(respostas).TestarAsaasAsync("https://api.asaas.com", "$aact", CancellationToken.None);

        Assert.False(resultado.Conectou);
        Assert.Contains("não respondeu", resultado.Mensagem);
    }

    // ---------- WhatsApp (Evolution) ----------

    [Fact]
    public async Task Whatsapp_conectado_quando_a_instancia_esta_aberta()
    {
        string chave = "";
        var respostas = new RespostasFixas(requisicao =>
        {
            chave = string.Join("", requisicao.Headers.GetValues("apikey"));
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"instance\":{\"instanceName\":\"previsio\",\"state\":\"open\"}}");
        });

        ResultadoTesteEmailDto resultado = await Criar(respostas).TestarWhatsAppAsync("http://evolution:8080/", "chave", "previsio", CancellationToken.None);

        Assert.True(resultado.Conectou);
        Assert.Equal("GET http://evolution:8080/instance/connectionState/previsio", Assert.Single(respostas.Chamadas));
        Assert.Equal("chave", chave);
    }

    [Fact]
    public async Task Whatsapp_desconectado_pede_o_qr_code()
    {
        var respostas = new RespostasFixas(_ => RespostasFixas.Json(HttpStatusCode.OK, "{\"instance\":{\"state\":\"close\"}}"));

        ResultadoTesteEmailDto resultado = await Criar(respostas).TestarWhatsAppAsync("http://evolution:8080", "chave", "previsio", CancellationToken.None);

        Assert.False(resultado.Conectou);
        Assert.Contains("close", resultado.Mensagem);
        Assert.Contains("QR code", resultado.Mensagem);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "recusou a chave")]
    [InlineData(HttpStatusCode.Forbidden, "recusou a chave")]
    [InlineData(HttpStatusCode.NotFound, "não existe")]
    [InlineData(HttpStatusCode.InternalServerError, "erro 500")]
    public async Task Whatsapp_recusado_vira_frase_para_a_tela(HttpStatusCode status, string trecho)
    {
        var respostas = new RespostasFixas(_ => RespostasFixas.Json(status, "{}"));

        ResultadoTesteEmailDto resultado = await Criar(respostas).TestarWhatsAppAsync("http://evolution:8080", "chave", "previsio", CancellationToken.None);

        Assert.False(resultado.Conectou);
        Assert.Contains(trecho, resultado.Mensagem);
    }

    [Theory]
    [InlineData("{\"instance\":{\"state\":\"open\"}}", "open")]
    [InlineData("{\"state\":\"connecting\"}", "connecting")]
    [InlineData("{\"instance\":{}}", "")]
    [InlineData("[]", "")]
    [InlineData("não é json", "")]
    public void Estado_da_instancia_nas_duas_versoes_da_evolution(string corpo, string esperado)
    {
        Assert.Equal(esperado, TesteServicosSaas.EstadoDaInstancia(corpo));
    }

    // ---------- Camada da configuração ----------

    [Fact]
    public void Camada_da_tela_vale_por_cima_e_as_opcoes_mudam_na_hora()
    {
        var camada = new SobreposicaoConfiguracaoSaas();
        var construtor = new ConfigurationBuilder();
        var servidor = new Dictionary<string, string?>();
        servidor["Smtp:Host"] = "smtp.servidor.com.br";
        servidor["Smtp:Remetente"] = "envio@servidor.com.br";
        construtor.AddInMemoryCollection(servidor);
        construtor.Add(camada);
        IConfigurationRoot configuracao = construtor.Build();
        var servicos = new ServiceCollection();
        servicos.Configure<SmtpOptions>(configuracao.GetSection(SmtpOptions.Secao));
        IOptionsMonitor<SmtpOptions> opcoes = servicos.BuildServiceProvider().GetRequiredService<IOptionsMonitor<SmtpOptions>>();
        Assert.Equal("smtp.servidor.com.br", opcoes.CurrentValue.Host);

        var tela = new Dictionary<string, string>();
        tela["smtp:host"] = "smtp.gmail.com";
        tela["Smtp:Remetente"] = "";
        camada.Aplicar(tela);

        Assert.Equal("smtp.gmail.com", opcoes.CurrentValue.Host);
        // Vazio na tela desliga, mesmo com o servidor preenchido
        Assert.Equal("", opcoes.CurrentValue.Remetente);
        Assert.False(opcoes.CurrentValue.Configurado);

        camada.Aplicar(new Dictionary<string, string>());

        Assert.Equal("smtp.servidor.com.br", opcoes.CurrentValue.Host);
        Assert.True(opcoes.CurrentValue.Configurado);
    }
}
