using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.ConfiguracoesSaas;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Infra.Configuracao;
using Previsio.Infra.Email;
using Previsio.Infra.WhatsApp;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.ConfiguracoesSaas;

/// <summary>
/// Tela "Configurações do SaaS" (admin da Soft.IO): cada seção salva vai para configuracoes_saas, com
/// senhas e chaves protegidas que nunca voltam, e passa a valer na hora por cima do appsettings
/// (a mesma camada que a API usa); seção nunca salva continua com a configuração do servidor.
/// </summary>
public class ConfiguracoesSaasServiceTests : IDisposable
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly SobreposicaoConfiguracaoSaas _sobreposicao = new SobreposicaoConfiguracaoSaas();
    private readonly TesteServicosDeTeste _teste = new TesteServicosDeTeste();
    private IConfigurationRoot _configuracao;

    public ConfiguracoesSaasServiceTests()
    {
        _configuracao = Configuracao(new Dictionary<string, string?>());
    }

    public void Dispose()
    {
        _db.Dispose();
    }

    // appsettings/variáveis de ambiente do servidor, com a camada da tela por cima (como no Program)
    private IConfigurationRoot Configuracao(Dictionary<string, string?> servidor)
    {
        var construtor = new ConfigurationBuilder();
        construtor.AddInMemoryCollection(servidor);
        construtor.Add(_sobreposicao);
        return construtor.Build();
    }

    private void Servidor(Dictionary<string, string?> valores)
    {
        _configuracao = Configuracao(valores);
    }

    private ConfiguracoesSaasService Servico(bool comTeste = true)
    {
        ITesteServicosSaas? teste = null;
        if (comTeste)
        {
            teste = _teste;
        }
        return new ConfiguracoesSaasService(
            new Repositorio<ConfiguracaoSaas>(_db),
            _protetor,
            _configuracao,
            _sobreposicao,
            _relogio,
            NullLogger<ConfiguracoesSaasService>.Instance,
            teste);
    }

    private static Dictionary<string, string?> SmtpDoServidor()
    {
        var valores = new Dictionary<string, string?>();
        valores["Smtp:Host"] = "smtp.servidor.com.br";
        valores["Smtp:Porta"] = "587";
        valores["Smtp:Usuario"] = "envio@servidor.com.br";
        valores["Smtp:Senha"] = "senha-do-servidor";
        valores["Smtp:Remetente"] = "envio@servidor.com.br";
        return valores;
    }

    private static DadosSmtpDto Gmail(string? senha = "abcd efgh ijkl mnop")
    {
        var dados = new DadosSmtpDto();
        dados.Host = " SMTP.Gmail.com ";
        dados.Porta = 587;
        dados.Ssl = false;
        dados.Usuario = " softio.teste@gmail.com ";
        dados.Senha = senha;
        dados.Remetente = " softio.teste@gmail.com ";
        dados.NomeRemetente = "";
        return dados;
    }

    private static DadosAsaasDto Asaas(bool producao, string? apiKey, string? token)
    {
        var dados = new DadosAsaasDto();
        dados.Producao = producao;
        dados.ApiKey = apiKey;
        dados.WebhookToken = token;
        return dados;
    }

    private static DadosWhatsAppDto Evolution(string? apiKey = "chave-evolution")
    {
        var dados = new DadosWhatsAppDto();
        dados.BaseUrl = " http://evolution:8080/ ";
        dados.ApiKey = apiKey;
        dados.Instancia = " previsio ";
        return dados;
    }

    private ConfiguracaoSaas Linha(string chave)
    {
        _db.ChangeTracker.Clear();
        return _db.ConfiguracoesSaas.Single(c => c.Chave == chave);
    }

    // As opções como a API lê (IOptionsMonitor sobre a mesma configuração)
    private IOptionsMonitor<T> Monitor<T>(string secao) where T : class
    {
        var servicos = new ServiceCollection();
        servicos.Configure<T>(_configuracao.GetSection(secao));
        return servicos.BuildServiceProvider().GetRequiredService<IOptionsMonitor<T>>();
    }

    // ---------- Leitura ----------

    [Fact]
    public async Task Sem_tela_salva_vale_o_servidor_e_a_senha_nunca_volta()
    {
        Servidor(SmtpDoServidor());

        ConfiguracoesSaasDto tela = await Servico().ObterAsync(CancellationToken.None);

        Assert.Equal(ConfiguracoesSaasService.OrigemServidor, tela.Smtp.Origem);
        Assert.Null(tela.Smtp.AlteradaEm);
        Assert.True(tela.Smtp.Configurada);
        Assert.True(tela.Smtp.SenhaInformada);
        Assert.Equal("smtp.servidor.com.br", tela.Smtp.Host);
        Assert.Equal("Previsio", tela.Smtp.NomeRemetente);
        Assert.DoesNotContain("senha-do-servidor", JsonSerializer.Serialize(tela));
    }

    [Fact]
    public async Task Sem_tela_nem_servidor_as_secoes_ficam_sem_configuracao()
    {
        ConfiguracoesSaasDto tela = await Servico().ObterAsync(CancellationToken.None);

        Assert.Equal(ConfiguracoesSaasService.OrigemNenhuma, tela.Smtp.Origem);
        Assert.Equal(ConfiguracoesSaasService.OrigemNenhuma, tela.Asaas.Origem);
        Assert.Equal(ConfiguracoesSaasService.OrigemNenhuma, tela.WhatsApp.Origem);
        Assert.Equal(ConfiguracoesSaasService.UrlAsaasSandbox, tela.Asaas.BaseUrl);
        Assert.False(tela.Asaas.Producao);
        // Prazos da cobrança têm padrão: valem os do servidor
        Assert.Equal(ConfiguracoesSaasService.OrigemServidor, tela.Cobranca.Origem);
        Assert.Equal(CobrancaOptions.DiasToleranciaPadrao, tela.Cobranca.DiasToleranciaInadimplencia);
        Assert.Equal(CobrancaOptions.DiasSomenteLeituraPadrao, tela.Cobranca.DiasSomenteLeitura);
    }

    [Theory]
    [InlineData("https://previsio.softio.com.br/#", "https://previsio.softio.com.br/api/cobranca/webhook/asaas")]
    [InlineData("https://previsio.softio.com.br/", "https://previsio.softio.com.br/api/cobranca/webhook/asaas")]
    [InlineData("", null)]
    public async Task Endereco_do_webhook_vem_do_site_do_previsio(string site, string? esperado)
    {
        var valores = new Dictionary<string, string?>();
        valores["Front:Url"] = site;
        Servidor(valores);

        ConfiguracoesSaasDto tela = await Servico().ObterAsync(CancellationToken.None);

        Assert.Equal(esperado, tela.Asaas.UrlWebhook);
    }

    // ---------- Gravação ----------

    [Fact]
    public async Task Salvar_o_smtp_protege_a_senha_e_passa_a_valer_na_hora_por_cima_do_servidor()
    {
        Servidor(SmtpDoServidor());
        IOptionsMonitor<SmtpOptions> opcoes = Monitor<SmtpOptions>("Smtp");
        Assert.Equal("smtp.servidor.com.br", opcoes.CurrentValue.Host);

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarSmtpAsync(Gmail(), CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(ConfiguracoesSaasService.OrigemTela, salvo.Valor!.Smtp.Origem);
        Assert.Equal(_relogio.Agora.UtcDateTime, salvo.Valor.Smtp.AlteradaEm);
        Assert.Equal("smtp.gmail.com", salvo.Valor.Smtp.Host);
        Assert.Equal("Previsio", salvo.Valor.Smtp.NomeRemetente);
        Assert.DoesNotContain("abcd efgh", JsonSerializer.Serialize(salvo.Valor));

        ConfiguracaoSaas senha = Linha("Smtp:Senha");
        Assert.True(senha.Protegido);
        Assert.NotEqual("abcd efgh ijkl mnop", senha.Valor);
        Assert.Equal("abcd efgh ijkl mnop", _protetor.Revelar(senha.Valor));

        // Sem reiniciar: a configuração e as opções já veem a tela
        Assert.Equal("smtp.gmail.com", opcoes.CurrentValue.Host);
        Assert.Equal("softio.teste@gmail.com", opcoes.CurrentValue.Usuario);
        Assert.Equal("abcd efgh ijkl mnop", opcoes.CurrentValue.Senha);
    }

    [Fact]
    public async Task Senha_em_branco_mantem_a_gravada()
    {
        await Servico().SalvarSmtpAsync(Gmail(), CancellationToken.None);
        DadosSmtpDto outraPorta = Gmail(senha: null);
        outraPorta.Porta = 465;
        outraPorta.Ssl = true;

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarSmtpAsync(outraPorta, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(465, salvo.Valor!.Smtp.Porta);
        Assert.True(salvo.Valor.Smtp.SenhaInformada);
        Assert.Equal("abcd efgh ijkl mnop", _protetor.Revelar(Linha("Smtp:Senha").Valor));
        Assert.Equal("abcd efgh ijkl mnop", _configuracao["Smtp:Senha"]);
    }

    [Fact]
    public async Task Trocar_o_servidor_ou_o_usuario_exige_a_senha()
    {
        await Servico().SalvarSmtpAsync(Gmail(), CancellationToken.None);
        DadosSmtpDto outroUsuario = Gmail(senha: "");
        outroUsuario.Usuario = "outra.conta@gmail.com";

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarSmtpAsync(outroUsuario, CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Contains("senha", salvo.Mensagem);
        Assert.Equal("softio.teste@gmail.com", _configuracao["Smtp:Usuario"]);
    }

    [Fact]
    public async Task Primeira_gravacao_sem_senha_guarda_a_do_servidor_protegida()
    {
        Servidor(SmtpDoServidor());
        var dados = new DadosSmtpDto();
        dados.Host = "smtp.servidor.com.br";
        dados.Porta = 465;
        dados.Ssl = true;
        dados.Usuario = "envio@servidor.com.br";
        dados.Remetente = "envio@servidor.com.br";

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarSmtpAsync(dados, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        ConfiguracaoSaas senha = Linha("Smtp:Senha");
        Assert.True(senha.Protegido);
        Assert.Equal("senha-do-servidor", _protetor.Revelar(senha.Valor));
    }

    [Fact]
    public async Task Smtp_sem_usuario_nao_guarda_senha()
    {
        DadosSmtpDto relay = Gmail(senha: null);
        relay.Usuario = "";
        relay.Host = "relay.interno";

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarSmtpAsync(relay, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.False(salvo.Valor!.Smtp.SenhaInformada);
        Assert.Equal("", Linha("Smtp:Senha").Valor);
    }

    [Theory]
    [InlineData("", 587, "softio.teste@gmail.com", "servidor SMTP")]
    [InlineData("smtp.gmail.com", 0, "softio.teste@gmail.com", "porta")]
    [InlineData("smtp.gmail.com", 587, "sem-arroba", "remetente")]
    public async Task Smtp_invalido_nao_grava(string host, int porta, string remetente, string trecho)
    {
        DadosSmtpDto dados = Gmail();
        dados.Host = host;
        dados.Porta = porta;
        dados.Remetente = remetente;

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarSmtpAsync(dados, CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Contains(trecho, salvo.Mensagem);
        Assert.Empty(_db.ConfiguracoesSaas);
    }

    [Fact]
    public async Task Desligar_o_whatsapp_apaga_a_chave_e_vale_vazio_por_cima_do_servidor()
    {
        var servidor = new Dictionary<string, string?>();
        servidor["WhatsApp:BaseUrl"] = "http://evolution:8080";
        servidor["WhatsApp:ApiKey"] = "chave-do-servidor";
        servidor["WhatsApp:Instancia"] = "previsio";
        Servidor(servidor);
        IOptionsMonitor<WhatsAppOptions> opcoes = Monitor<WhatsAppOptions>("WhatsApp");
        Assert.True(opcoes.CurrentValue.Completo);
        var desligar = new DadosWhatsAppDto();
        desligar.Desligar = true;

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarWhatsAppAsync(desligar, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(ConfiguracoesSaasService.OrigemTela, salvo.Valor!.WhatsApp.Origem);
        Assert.False(salvo.Valor.WhatsApp.Configurada);
        Assert.False(salvo.Valor.WhatsApp.ApiKeyInformada);
        Assert.Equal("", _configuracao["WhatsApp:ApiKey"]);
        Assert.False(opcoes.CurrentValue.Completo);
    }

    [Fact]
    public async Task Whatsapp_salvo_vale_nas_opcoes_e_a_chave_e_mantida_se_o_endereco_nao_muda()
    {
        await Servico().SalvarWhatsAppAsync(Evolution(), CancellationToken.None);

        Resultado<ConfiguracoesSaasDto> mesmaUrl = await Servico().SalvarWhatsAppAsync(Evolution(apiKey: null), CancellationToken.None);
        DadosWhatsAppDto outraUrl = Evolution(apiKey: null);
        outraUrl.BaseUrl = "https://evolution.softio.com.br";
        Resultado<ConfiguracoesSaasDto> urlNova = await Servico().SalvarWhatsAppAsync(outraUrl, CancellationToken.None);

        Assert.True(mesmaUrl.Sucesso, mesmaUrl.Mensagem);
        Assert.Equal("http://evolution:8080", mesmaUrl.Valor!.WhatsApp.BaseUrl);
        Assert.Equal("previsio", mesmaUrl.Valor.WhatsApp.Instancia);
        Assert.False(urlNova.Sucesso);
        WhatsAppOptions opcoes = Monitor<WhatsAppOptions>("WhatsApp").CurrentValue;
        Assert.True(opcoes.Completo);
        Assert.Equal("chave-evolution", opcoes.ApiKey);
    }

    [Fact]
    public async Task Whatsapp_exige_endereco_http()
    {
        DadosWhatsAppDto dados = Evolution();
        dados.BaseUrl = "evolution:8080";

        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarWhatsAppAsync(dados, CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Contains("http", salvo.Mensagem);
    }

    [Fact]
    public async Task Asaas_exige_o_token_do_webhook_e_troca_de_ambiente_exige_chave_nova()
    {
        Resultado<ConfiguracoesSaasDto> semToken = await Servico().SalvarAsaasAsync(Asaas(false, "$aact_sandbox", null), CancellationToken.None);
        Resultado<ConfiguracoesSaasDto> sandbox = await Servico().SalvarAsaasAsync(Asaas(false, "$aact_sandbox", "token-webhook"), CancellationToken.None);
        Resultado<ConfiguracoesSaasDto> producaoSemChave = await Servico().SalvarAsaasAsync(Asaas(true, null, null), CancellationToken.None);
        Resultado<ConfiguracoesSaasDto> producao = await Servico().SalvarAsaasAsync(Asaas(true, "$aact_producao", null), CancellationToken.None);

        Assert.False(semToken.Sucesso);
        Assert.Contains("webhook", semToken.Mensagem);
        Assert.True(sandbox.Sucesso, sandbox.Mensagem);
        Assert.False(producaoSemChave.Sucesso);
        Assert.Contains("ambiente", producaoSemChave.Mensagem);
        Assert.True(producao.Sucesso, producao.Mensagem);
        Assert.True(producao.Valor!.Asaas.Producao);
        Assert.Equal(ConfiguracoesSaasService.UrlAsaasProducao, _configuracao["Asaas:BaseUrl"]);
        Assert.Equal("$aact_producao", _configuracao["Asaas:ApiKey"]);
        // O token do webhook continua o gravado
        Assert.Equal("token-webhook", _configuracao["Asaas:WebhookToken"]);
        Assert.DoesNotContain("$aact", JsonSerializer.Serialize(producao.Valor));
    }

    [Fact]
    public async Task Prazos_da_cobranca_valem_nas_opcoes_e_fora_da_faixa_nao_gravam()
    {
        var foraDaFaixa = new DadosCobrancaDto();
        foraDaFaixa.DiasToleranciaInadimplencia = 0;
        foraDaFaixa.DiasSomenteLeitura = 30;
        var dados = new DadosCobrancaDto();
        dados.DiasToleranciaInadimplencia = 10;
        dados.DiasSomenteLeitura = 45;

        Resultado<ConfiguracoesSaasDto> invalido = await Servico().SalvarCobrancaAsync(foraDaFaixa, CancellationToken.None);
        Resultado<ConfiguracoesSaasDto> salvo = await Servico().SalvarCobrancaAsync(dados, CancellationToken.None);

        Assert.False(invalido.Sucesso);
        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(ConfiguracoesSaasService.OrigemTela, salvo.Valor!.Cobranca.Origem);
        CobrancaOptions opcoes = Monitor<CobrancaOptions>("Cobranca").CurrentValue;
        Assert.Equal(10, opcoes.DiasToleranciaInadimplencia);
        Assert.Equal(45, opcoes.DiasSomenteLeitura);
    }

    // ---------- Subida da API ----------

    [Fact]
    public async Task Ao_subir_o_que_esta_salvo_volta_por_cima_do_servidor()
    {
        await Servico().SalvarSmtpAsync(Gmail(), CancellationToken.None);
        // Outra subida: camada nova, vazia, até recarregar
        var novaCamada = new SobreposicaoConfiguracaoSaas();
        var construtor = new ConfigurationBuilder();
        construtor.AddInMemoryCollection(SmtpDoServidor());
        construtor.Add(novaCamada);
        IConfigurationRoot configuracao = construtor.Build();
        Assert.Equal("smtp.servidor.com.br", configuracao["Smtp:Host"]);
        var servico = new ConfiguracoesSaasService(
            new Repositorio<ConfiguracaoSaas>(_db), _protetor, configuracao, novaCamada, _relogio,
            NullLogger<ConfiguracoesSaasService>.Instance);

        await servico.RecarregarAsync(CancellationToken.None);

        Assert.Equal("smtp.gmail.com", configuracao["Smtp:Host"]);
        Assert.Equal("abcd efgh ijkl mnop", configuracao["Smtp:Senha"]);
    }

    [Fact]
    public async Task Senha_que_nao_abre_vale_vazia_sem_derrubar_a_subida()
    {
        var linha = new ConfiguracaoSaas();
        linha.Chave = "Smtp:Senha";
        linha.Valor = "protegido-com-chaves-que-se-perderam";
        linha.Protegido = true;
        _db.ConfiguracoesSaas.Add(linha);
        await _db.SaveChangesAsync();

        Dictionary<string, string> valores = await Servico().ValoresAsync(CancellationToken.None);

        Assert.Equal("", valores["Smtp:Senha"]);
    }

    [Fact]
    public async Task So_as_chaves_da_tela_entram_na_configuracao()
    {
        var intrusa = new ConfiguracaoSaas();
        intrusa.Chave = "Jwt:Chave";
        intrusa.Valor = "chave-falsa";
        _db.ConfiguracoesSaas.Add(intrusa);
        var conexao = new ConfiguracaoSaas();
        conexao.Chave = "ConnectionStrings:Previsio";
        conexao.Valor = "Host=outro";
        _db.ConfiguracoesSaas.Add(conexao);
        await _db.SaveChangesAsync();

        await Servico().RecarregarAsync(CancellationToken.None);

        Assert.Null(_configuracao["Jwt:Chave"]);
        Assert.Null(_configuracao["ConnectionStrings:Previsio"]);
    }

    // ---------- Testes da tela ----------

    [Fact]
    public async Task Testar_o_smtp_com_senha_em_branco_usa_a_gravada_e_nao_grava_nada()
    {
        await Servico().SalvarSmtpAsync(Gmail(), CancellationToken.None);
        DateTime gravadaEm = Linha("Smtp:Host").AlteradaEm;
        _relogio.Agora = _relogio.Agora.AddHours(1);
        DadosSmtpDto dados = Gmail(senha: null);
        dados.Porta = 465;

        Resultado<ResultadoTesteEmailDto> teste = await Servico().TestarSmtpAsync(dados, " admin@softio.com.br ", CancellationToken.None);

        Assert.True(teste.Sucesso, teste.Mensagem);
        Assert.True(teste.Valor!.Conectou);
        Assert.Equal("admin@softio.com.br", _teste.Para);
        Assert.Equal("smtp.gmail.com", _teste.Smtp!.Host);
        Assert.Equal(465, _teste.Smtp.Porta);
        Assert.Equal("abcd efgh ijkl mnop", _teste.Smtp.Senha);
        Assert.Equal(gravadaEm, Linha("Smtp:Host").AlteradaEm);
        Assert.Equal("587", Linha("Smtp:Porta").Valor);
    }

    [Fact]
    public async Task Testar_o_smtp_sem_email_do_admin_nao_envia()
    {
        Resultado<ResultadoTesteEmailDto> teste = await Servico().TestarSmtpAsync(Gmail(), "", CancellationToken.None);

        Assert.False(teste.Sucesso);
        Assert.Null(_teste.Smtp);
    }

    [Fact]
    public async Task Testar_o_asaas_nao_exige_o_token_e_usa_o_ambiente_escolhido()
    {
        Resultado<ResultadoTesteEmailDto> teste = await Servico().TestarAsaasAsync(Asaas(true, "$aact_producao", null), CancellationToken.None);

        Assert.True(teste.Sucesso, teste.Mensagem);
        Assert.Equal(ConfiguracoesSaasService.UrlAsaasProducao, _teste.BaseUrl);
        Assert.Equal("$aact_producao", _teste.ApiKey);
        Assert.Empty(_db.ConfiguracoesSaas);
    }

    [Fact]
    public async Task Testar_o_whatsapp_com_chave_em_branco_usa_a_do_servidor()
    {
        var servidor = new Dictionary<string, string?>();
        servidor["WhatsApp:BaseUrl"] = "http://evolution:8080";
        servidor["WhatsApp:ApiKey"] = "chave-do-servidor";
        servidor["WhatsApp:Instancia"] = "previsio";
        Servidor(servidor);

        Resultado<ResultadoTesteEmailDto> teste = await Servico().TestarWhatsAppAsync(Evolution(apiKey: null), CancellationToken.None);

        Assert.True(teste.Sucesso, teste.Mensagem);
        Assert.Equal("http://evolution:8080", _teste.BaseUrl);
        Assert.Equal("chave-do-servidor", _teste.ApiKey);
        Assert.Equal("previsio", _teste.Instancia);
    }

    [Fact]
    public async Task Sem_o_servico_de_teste_a_tela_avisa()
    {
        Resultado<ResultadoTesteEmailDto> teste = await Servico(comTeste: false).TestarAsaasAsync(Asaas(false, "$aact", null), CancellationToken.None);

        Assert.False(teste.Sucesso);
        Assert.Equal(ConfiguracoesSaasService.MensagemSemTeste, teste.Mensagem);
    }

    // Guarda o que a tela mandou testar; sempre "conectou"
    private sealed class TesteServicosDeTeste : ITesteServicosSaas
    {
        public DadosSmtpDto? Smtp { get; private set; }
        public string? Para { get; private set; }
        public string? BaseUrl { get; private set; }
        public string? ApiKey { get; private set; }
        public string? Instancia { get; private set; }

        public Task<ResultadoTesteEmailDto> EnviarEmailTesteAsync(DadosSmtpDto servidor, string para, CancellationToken cancelamento)
        {
            Smtp = servidor;
            Para = para;
            return Task.FromResult(Conectou());
        }

        public Task<ResultadoTesteEmailDto> TestarAsaasAsync(string baseUrl, string apiKey, CancellationToken cancelamento)
        {
            BaseUrl = baseUrl;
            ApiKey = apiKey;
            return Task.FromResult(Conectou());
        }

        public Task<ResultadoTesteEmailDto> TestarWhatsAppAsync(string baseUrl, string apiKey, string instancia, CancellationToken cancelamento)
        {
            BaseUrl = baseUrl;
            ApiKey = apiKey;
            Instancia = instancia;
            return Task.FromResult(Conectou());
        }

        private static ResultadoTesteEmailDto Conectou()
        {
            var resultado = new ResultadoTesteEmailDto();
            resultado.Conectou = true;
            resultado.Mensagem = "ok";
            return resultado;
        }
    }
}
