using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.ConfiguracoesSaas;

/// <summary>
/// Tela "Configurações do SaaS" (só o admin da Soft.IO): e-mail de saída (Smtp), cobrança pelo Asaas,
/// prazos da cobrança e WhatsApp. Cada seção salva na tela vai para a tabela configuracoes_saas
/// (senhas e chaves protegidas) e passa a valer por cima do appsettings e das variáveis de ambiente,
/// na hora; seção nunca salva continua com a configuração do servidor.
/// Só as chaves de Chaves podem ser gravadas: banco, login (Jwt) e chaves de proteção nunca vêm da tela.
/// </summary>
public class ConfiguracoesSaasService
{
    public const string OrigemTela = "Tela";
    public const string OrigemServidor = "Servidor";
    public const string OrigemNenhuma = "Nenhuma";

    public const string SecaoSmtp = "Smtp";
    public const string SecaoAsaas = "Asaas";
    public const string SecaoCobranca = "Cobranca";
    public const string SecaoWhatsApp = "WhatsApp";

    public const string UrlAsaasSandbox = "https://api-sandbox.asaas.com";
    public const string UrlAsaasProducao = "https://api.asaas.com";
    public const string CaminhoWebhookAsaas = "/api/cobranca/webhook/asaas";

    public const string MensagemSemTeste = "O teste não está disponível neste servidor.";

    // Tudo o que a tela pode gravar, no formato do appsettings ("Secao:Campo")
    public static readonly string[] Chaves =
    {
        "Smtp:Host", "Smtp:Porta", "Smtp:Ssl", "Smtp:Usuario", "Smtp:Senha", "Smtp:Remetente", "Smtp:NomeRemetente",
        "Asaas:BaseUrl", "Asaas:ApiKey", "Asaas:WebhookToken",
        "Cobranca:DiasToleranciaInadimplencia", "Cobranca:DiasSomenteLeitura",
        "WhatsApp:BaseUrl", "WhatsApp:ApiKey", "WhatsApp:Instancia"
    };

    // Gravadas protegidas e nunca devolvidas
    public static readonly string[] Segredos = { "Smtp:Senha", "Asaas:ApiKey", "Asaas:WebhookToken", "WhatsApp:ApiKey" };

    private const int TamanhoMaximo = 200;

    private readonly IRepositorio<ConfiguracaoSaas> _configuracoes;
    private readonly IProtetorSegredos _protetor;
    private readonly IConfiguration _configuracao;
    private readonly ISobreposicaoConfiguracao _sobreposicao;
    private readonly TimeProvider _relogio;
    private readonly ILogger<ConfiguracoesSaasService> _logger;
    private readonly ITesteServicosSaas? _teste;

    // "teste" opcional: só a tela testa
    public ConfiguracoesSaasService(
        IRepositorio<ConfiguracaoSaas> configuracoes,
        IProtetorSegredos protetor,
        IConfiguration configuracao,
        ISobreposicaoConfiguracao sobreposicao,
        TimeProvider relogio,
        ILogger<ConfiguracoesSaasService> logger,
        ITesteServicosSaas? teste = null)
    {
        _configuracoes = configuracoes;
        _protetor = protetor;
        _configuracao = configuracao;
        _sobreposicao = sobreposicao;
        _relogio = relogio;
        _logger = logger;
        _teste = teste;
    }

    // ---------- Leitura ----------

    public async Task<ConfiguracoesSaasDto> ObterAsync(CancellationToken cancelamento)
    {
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        var dto = new ConfiguracoesSaasDto();

        dto.Smtp.Host = Valor(linhas, "Smtp:Host", "");
        dto.Smtp.Porta = Inteiro(Valor(linhas, "Smtp:Porta", "587"), 587);
        dto.Smtp.Ssl = Logico(Valor(linhas, "Smtp:Ssl", "false"));
        dto.Smtp.Usuario = Valor(linhas, "Smtp:Usuario", "");
        dto.Smtp.SenhaInformada = SegredoInformado(linhas, "Smtp:Senha");
        dto.Smtp.Remetente = Valor(linhas, "Smtp:Remetente", "");
        dto.Smtp.NomeRemetente = Valor(linhas, "Smtp:NomeRemetente", "Previsio");
        dto.Smtp.Configurada = dto.Smtp.Host != "" && dto.Smtp.Remetente != "";
        PreencherOrigem(dto.Smtp, linhas, SecaoSmtp);

        dto.Asaas.BaseUrl = Valor(linhas, "Asaas:BaseUrl", UrlAsaasSandbox);
        dto.Asaas.Producao = EhProducao(dto.Asaas.BaseUrl);
        dto.Asaas.ApiKeyInformada = SegredoInformado(linhas, "Asaas:ApiKey");
        dto.Asaas.WebhookTokenInformado = SegredoInformado(linhas, "Asaas:WebhookToken");
        dto.Asaas.Configurada = dto.Asaas.ApiKeyInformada;
        dto.Asaas.UrlWebhook = UrlWebhook();
        PreencherOrigem(dto.Asaas, linhas, SecaoAsaas);

        dto.Cobranca.DiasToleranciaInadimplencia = Inteiro(Valor(linhas, "Cobranca:DiasToleranciaInadimplencia", "7"), 7);
        dto.Cobranca.DiasSomenteLeitura = Inteiro(Valor(linhas, "Cobranca:DiasSomenteLeitura", "30"), 30);
        dto.Cobranca.Configurada = true;
        PreencherOrigem(dto.Cobranca, linhas, SecaoCobranca);

        dto.WhatsApp.BaseUrl = Valor(linhas, "WhatsApp:BaseUrl", "");
        dto.WhatsApp.ApiKeyInformada = SegredoInformado(linhas, "WhatsApp:ApiKey");
        dto.WhatsApp.Instancia = Valor(linhas, "WhatsApp:Instancia", "");
        dto.WhatsApp.Configurada = dto.WhatsApp.BaseUrl != "" && dto.WhatsApp.ApiKeyInformada && dto.WhatsApp.Instancia != "";
        PreencherOrigem(dto.WhatsApp, linhas, SecaoWhatsApp);

        return dto;
    }

    /// <summary>
    /// Os valores salvos na tela, já abertos, para a camada da configuração. Senha que não abre
    /// (chaves de proteção trocadas) vale vazia e vai para o log: a tela pede para informar de novo.
    /// </summary>
    public async Task<Dictionary<string, string>> ValoresAsync(CancellationToken cancelamento)
    {
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        var valores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (ConfiguracaoSaas linha in linhas)
        {
            if (!Chaves.Contains(linha.Chave))
            {
                continue;
            }
            valores[linha.Chave] = Aberto(linha);
        }
        return valores;
    }

    /// <summary>Põe o que está salvo na tela por cima da configuração do servidor (subida da API e cada gravação).</summary>
    public async Task RecarregarAsync(CancellationToken cancelamento)
    {
        _sobreposicao.Aplicar(await ValoresAsync(cancelamento));
    }

    // ---------- Gravação ----------

    public async Task<Resultado<ConfiguracoesSaasDto>> SalvarSmtpAsync(DadosSmtpDto dados, CancellationToken cancelamento)
    {
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararSmtp(dados, linhas);
        return await GravarAsync(SecaoSmtp, preparado, linhas, cancelamento);
    }

    public async Task<Resultado<ConfiguracoesSaasDto>> SalvarAsaasAsync(DadosAsaasDto dados, CancellationToken cancelamento)
    {
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararAsaas(dados, linhas);
        return await GravarAsync(SecaoAsaas, preparado, linhas, cancelamento);
    }

    public async Task<Resultado<ConfiguracoesSaasDto>> SalvarCobrancaAsync(DadosCobrancaDto dados, CancellationToken cancelamento)
    {
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararCobranca(dados);
        return await GravarAsync(SecaoCobranca, preparado, linhas, cancelamento);
    }

    public async Task<Resultado<ConfiguracoesSaasDto>> SalvarWhatsAppAsync(DadosWhatsAppDto dados, CancellationToken cancelamento)
    {
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararWhatsApp(dados, linhas);
        return await GravarAsync(SecaoWhatsApp, preparado, linhas, cancelamento);
    }

    // ---------- Testes (nada é gravado) ----------

    /// <summary>Manda um e-mail de teste para "para" (o admin logado) com os dados digitados.</summary>
    public async Task<Resultado<ResultadoTesteEmailDto>> TestarSmtpAsync(DadosSmtpDto dados, string para, CancellationToken cancelamento)
    {
        if (_teste == null)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido(MensagemSemTeste);
        }
        if (!EmailValido(para))
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido("Seu usuário não tem um e-mail válido para receber o teste.");
        }
        var paraTestar = new DadosSmtpDto();
        paraTestar.Host = dados.Host;
        paraTestar.Porta = dados.Porta;
        paraTestar.Ssl = dados.Ssl;
        paraTestar.Usuario = dados.Usuario;
        paraTestar.Senha = dados.Senha;
        paraTestar.Remetente = dados.Remetente;
        paraTestar.NomeRemetente = dados.NomeRemetente;
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararSmtp(paraTestar, linhas);
        if (!preparado.Sucesso)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido(preparado.Mensagem!);
        }
        Dictionary<string, ValorSecao> valores = preparado.Valor!;
        var servidor = new DadosSmtpDto();
        servidor.Host = valores["Smtp:Host"].Texto;
        servidor.Porta = Inteiro(valores["Smtp:Porta"].Texto, 587);
        servidor.Ssl = Logico(valores["Smtp:Ssl"].Texto);
        servidor.Usuario = valores["Smtp:Usuario"].Texto;
        servidor.Senha = AbertoParaTeste(linhas, "Smtp:Senha", valores["Smtp:Senha"]);
        servidor.Remetente = valores["Smtp:Remetente"].Texto;
        servidor.NomeRemetente = valores["Smtp:NomeRemetente"].Texto;
        return Resultado<ResultadoTesteEmailDto>.Ok(await _teste.EnviarEmailTesteAsync(servidor, para.Trim(), cancelamento));
    }

    public async Task<Resultado<ResultadoTesteEmailDto>> TestarAsaasAsync(DadosAsaasDto dados, CancellationToken cancelamento)
    {
        if (_teste == null)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido(MensagemSemTeste);
        }
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        var paraTestar = new DadosAsaasDto();
        paraTestar.Producao = dados.Producao;
        paraTestar.ApiKey = dados.ApiKey;
        // O token do webhook não entra no teste: só a chave da API é conferida
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararAsaas(paraTestar, linhas, exigirToken: false);
        if (!preparado.Sucesso)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido(preparado.Mensagem!);
        }
        Dictionary<string, ValorSecao> valores = preparado.Valor!;
        string apiKey = AbertoParaTeste(linhas, "Asaas:ApiKey", valores["Asaas:ApiKey"]);
        return Resultado<ResultadoTesteEmailDto>.Ok(await _teste.TestarAsaasAsync(valores["Asaas:BaseUrl"].Texto, apiKey, cancelamento));
    }

    public async Task<Resultado<ResultadoTesteEmailDto>> TestarWhatsAppAsync(DadosWhatsAppDto dados, CancellationToken cancelamento)
    {
        if (_teste == null)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido(MensagemSemTeste);
        }
        List<ConfiguracaoSaas> linhas = await LinhasAsync(cancelamento);
        var paraTestar = new DadosWhatsAppDto();
        paraTestar.BaseUrl = dados.BaseUrl;
        paraTestar.ApiKey = dados.ApiKey;
        paraTestar.Instancia = dados.Instancia;
        Resultado<Dictionary<string, ValorSecao>> preparado = PrepararWhatsApp(paraTestar, linhas);
        if (!preparado.Sucesso)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido(preparado.Mensagem!);
        }
        Dictionary<string, ValorSecao> valores = preparado.Valor!;
        string apiKey = AbertoParaTeste(linhas, "WhatsApp:ApiKey", valores["WhatsApp:ApiKey"]);
        return Resultado<ResultadoTesteEmailDto>.Ok(await _teste.TestarWhatsAppAsync(
            valores["WhatsApp:BaseUrl"].Texto, apiKey, valores["WhatsApp:Instancia"].Texto, cancelamento));
    }

    // ---------- Regras de cada seção ----------

    private Resultado<Dictionary<string, ValorSecao>> PrepararSmtp(DadosSmtpDto dados, List<ConfiguracaoSaas> linhas)
    {
        var valores = new Dictionary<string, ValorSecao>();
        if (dados.Desligar)
        {
            valores["Smtp:Host"] = ValorSecao.Comum("");
            valores["Smtp:Porta"] = ValorSecao.Comum("587");
            valores["Smtp:Ssl"] = ValorSecao.Comum("false");
            valores["Smtp:Usuario"] = ValorSecao.Comum("");
            valores["Smtp:Senha"] = ValorSecao.Segredo("");
            valores["Smtp:Remetente"] = ValorSecao.Comum("");
            valores["Smtp:NomeRemetente"] = ValorSecao.Comum("Previsio");
            return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
        }

        string host = (dados.Host ?? "").Trim().ToLowerInvariant();
        string usuario = (dados.Usuario ?? "").Trim();
        string remetente = (dados.Remetente ?? "").Trim();
        string nome = (dados.NomeRemetente ?? "").Trim();
        if (nome == "")
        {
            nome = "Previsio";
        }
        if (host == "" || host.Length > TamanhoMaximo || host.Any(char.IsWhiteSpace))
        {
            return Invalido("Informe o servidor SMTP (no Gmail, smtp.gmail.com).");
        }
        if (dados.Porta <= 0 || dados.Porta > 65535)
        {
            return Invalido("Informe uma porta entre 1 e 65535 (587 com STARTTLS ou 465 com SSL).");
        }
        if (usuario.Length > TamanhoMaximo)
        {
            return Invalido("O usuário do SMTP tem no máximo 200 caracteres.");
        }
        if (!EmailValido(remetente))
        {
            return Invalido("Informe o e-mail do remetente (no Gmail, o mesmo da conta).");
        }
        if (nome.Length > 100)
        {
            return Invalido("O nome do remetente tem no máximo 100 caracteres.");
        }

        ValorSecao senha;
        string senhaDigitada = dados.Senha ?? "";
        if (senhaDigitada.Trim() != "")
        {
            senha = ValorSecao.Segredo(senhaDigitada);
        }
        else if (usuario == "")
        {
            // Servidor sem autenticação (relay interno): sem senha
            senha = ValorSecao.Segredo("");
        }
        else
        {
            bool mudou = !Igual(Valor(linhas, "Smtp:Host", ""), host) || !Igual(Valor(linhas, "Smtp:Usuario", ""), usuario);
            if (mudou || !SegredoInformado(linhas, "Smtp:Senha"))
            {
                return Invalido("Informe a senha do e-mail (no Gmail, a senha de app): o servidor ou o usuário mudou, ou não há senha gravada.");
            }
            senha = ValorSecao.Manter();
        }

        valores["Smtp:Host"] = ValorSecao.Comum(host);
        valores["Smtp:Porta"] = ValorSecao.Comum(dados.Porta.ToString(CultureInfo.InvariantCulture));
        valores["Smtp:Ssl"] = ValorSecao.Comum(dados.Ssl ? "true" : "false");
        valores["Smtp:Usuario"] = ValorSecao.Comum(usuario);
        valores["Smtp:Senha"] = senha;
        valores["Smtp:Remetente"] = ValorSecao.Comum(remetente);
        valores["Smtp:NomeRemetente"] = ValorSecao.Comum(nome);
        return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
    }

    private Resultado<Dictionary<string, ValorSecao>> PrepararAsaas(DadosAsaasDto dados, List<ConfiguracaoSaas> linhas, bool exigirToken = true)
    {
        var valores = new Dictionary<string, ValorSecao>();
        string baseUrlAtual = Valor(linhas, "Asaas:BaseUrl", UrlAsaasSandbox);
        if (dados.Desligar)
        {
            valores["Asaas:BaseUrl"] = ValorSecao.Comum(baseUrlAtual);
            valores["Asaas:ApiKey"] = ValorSecao.Segredo("");
            valores["Asaas:WebhookToken"] = ValorSecao.Segredo("");
            return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
        }

        string baseUrl = UrlAsaasSandbox;
        if (dados.Producao)
        {
            baseUrl = UrlAsaasProducao;
        }

        ValorSecao apiKey;
        string chaveDigitada = (dados.ApiKey ?? "").Trim();
        if (chaveDigitada != "")
        {
            if (chaveDigitada.Length > 500 || chaveDigitada.Any(char.IsWhiteSpace))
            {
                return Invalido("A chave da API do Asaas não pode ter espaços.");
            }
            apiKey = ValorSecao.Segredo(chaveDigitada);
        }
        else
        {
            if (EhProducao(baseUrlAtual) != dados.Producao)
            {
                return Invalido("Informe a chave da API do ambiente novo: a chave do sandbox não serve na produção (e a da produção não serve no sandbox).");
            }
            if (!SegredoInformado(linhas, "Asaas:ApiKey"))
            {
                return Invalido("Informe a chave da API do Asaas (Integrações › Chave de API no painel do Asaas).");
            }
            apiKey = ValorSecao.Manter();
        }

        ValorSecao token;
        string tokenDigitado = (dados.WebhookToken ?? "").Trim();
        if (tokenDigitado != "")
        {
            if (tokenDigitado.Length > 255 || tokenDigitado.Any(char.IsWhiteSpace))
            {
                return Invalido("O token do webhook tem até 255 caracteres, sem espaços.");
            }
            token = ValorSecao.Segredo(tokenDigitado);
        }
        else
        {
            if (exigirToken && !SegredoInformado(linhas, "Asaas:WebhookToken"))
            {
                return Invalido("Informe o token do webhook: o mesmo cadastrado no webhook do painel do Asaas (sem ele os pagamentos não chegam).");
            }
            token = ValorSecao.Manter();
        }

        valores["Asaas:BaseUrl"] = ValorSecao.Comum(baseUrl);
        valores["Asaas:ApiKey"] = apiKey;
        valores["Asaas:WebhookToken"] = token;
        return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
    }

    private static Resultado<Dictionary<string, ValorSecao>> PrepararCobranca(DadosCobrancaDto dados)
    {
        if (dados.DiasToleranciaInadimplencia < 1 || dados.DiasToleranciaInadimplencia > 60)
        {
            return Invalido("A tolerância da inadimplência vai de 1 a 60 dias.");
        }
        if (dados.DiasSomenteLeitura < 1 || dados.DiasSomenteLeitura > 365)
        {
            return Invalido("Os dias de somente leitura vão de 1 a 365.");
        }
        var valores = new Dictionary<string, ValorSecao>();
        valores["Cobranca:DiasToleranciaInadimplencia"] = ValorSecao.Comum(dados.DiasToleranciaInadimplencia.ToString(CultureInfo.InvariantCulture));
        valores["Cobranca:DiasSomenteLeitura"] = ValorSecao.Comum(dados.DiasSomenteLeitura.ToString(CultureInfo.InvariantCulture));
        return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
    }

    private Resultado<Dictionary<string, ValorSecao>> PrepararWhatsApp(DadosWhatsAppDto dados, List<ConfiguracaoSaas> linhas)
    {
        var valores = new Dictionary<string, ValorSecao>();
        if (dados.Desligar)
        {
            valores["WhatsApp:BaseUrl"] = ValorSecao.Comum(Valor(linhas, "WhatsApp:BaseUrl", ""));
            valores["WhatsApp:ApiKey"] = ValorSecao.Segredo("");
            valores["WhatsApp:Instancia"] = ValorSecao.Comum(Valor(linhas, "WhatsApp:Instancia", ""));
            return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
        }

        string baseUrl = (dados.BaseUrl ?? "").Trim().TrimEnd('/');
        string instancia = (dados.Instancia ?? "").Trim();
        if (!UrlValida(baseUrl))
        {
            return Invalido("Informe o endereço da Evolution API, com http:// ou https:// (ex.: http://evolution:8080).");
        }
        if (instancia == "" || instancia.Length > 100)
        {
            return Invalido("Informe a instância da Evolution conectada ao número do Previsio.");
        }

        ValorSecao apiKey;
        string chaveDigitada = (dados.ApiKey ?? "").Trim();
        if (chaveDigitada != "")
        {
            if (chaveDigitada.Length > 500 || chaveDigitada.Any(char.IsWhiteSpace))
            {
                return Invalido("A chave da Evolution API não pode ter espaços.");
            }
            apiKey = ValorSecao.Segredo(chaveDigitada);
        }
        else
        {
            bool mudou = !Igual(Valor(linhas, "WhatsApp:BaseUrl", "").TrimEnd('/'), baseUrl);
            if (mudou || !SegredoInformado(linhas, "WhatsApp:ApiKey"))
            {
                return Invalido("Informe a chave da Evolution API (AUTHENTICATION_API_KEY): o endereço mudou, ou não há chave gravada.");
            }
            apiKey = ValorSecao.Manter();
        }

        valores["WhatsApp:BaseUrl"] = ValorSecao.Comum(baseUrl);
        valores["WhatsApp:ApiKey"] = apiKey;
        valores["WhatsApp:Instancia"] = ValorSecao.Comum(instancia);
        return Resultado<Dictionary<string, ValorSecao>>.Ok(valores);
    }

    // ---------- Apoio ----------

    // Grava a seção inteira (toda chave dela) e aplica na hora
    private async Task<Resultado<ConfiguracoesSaasDto>> GravarAsync(
        string secao, Resultado<Dictionary<string, ValorSecao>> preparado, List<ConfiguracaoSaas> linhas, CancellationToken cancelamento)
    {
        if (!preparado.Sucesso)
        {
            return Resultado<ConfiguracoesSaasDto>.Invalido(preparado.Mensagem!);
        }
        DateTime agora = _relogio.GetUtcNow().UtcDateTime;
        string prefixo = secao + ":";
        List<ConfiguracaoSaas> daSecao = await _configuracoes.Consultar()
            .Where(c => c.Chave.StartsWith(prefixo))
            .ToListAsync(cancelamento);
        foreach (KeyValuePair<string, ValorSecao> item in preparado.Valor!)
        {
            string gravar = Gravavel(linhas, item.Key, item.Value);
            ConfiguracaoSaas? linha = daSecao.FirstOrDefault(c => c.Chave == item.Key);
            if (linha == null)
            {
                linha = new ConfiguracaoSaas();
                linha.Chave = item.Key;
                _configuracoes.Adicionar(linha);
            }
            linha.Valor = gravar;
            linha.Protegido = item.Value.EhSegredo;
            linha.AlteradaEm = agora;
        }
        await _configuracoes.SalvarAsync(cancelamento);
        await RecarregarAsync(cancelamento);
        return Resultado<ConfiguracoesSaasDto>.Ok(await ObterAsync(cancelamento));
    }

    // O que vai para o banco: segredo protegido; "manter" copia o atual (da tela, ou do servidor protegido)
    private string Gravavel(List<ConfiguracaoSaas> linhas, string chave, ValorSecao valor)
    {
        if (!valor.EhSegredo)
        {
            return valor.Texto;
        }
        if (!valor.ManterAtual)
        {
            if (valor.Texto == "")
            {
                return "";
            }
            return _protetor.Proteger(valor.Texto);
        }
        if (DaTela(linhas, SecaoDe(chave)))
        {
            ConfiguracaoSaas? linha = linhas.FirstOrDefault(l => l.Chave == chave);
            if (linha == null)
            {
                return "";
            }
            return linha.Valor;
        }
        string doServidor = _configuracao[chave] ?? "";
        if (doServidor == "")
        {
            return "";
        }
        return _protetor.Proteger(doServidor);
    }

    // O segredo aberto para um teste: o digitado, ou o atual (da tela ou do servidor)
    private string AbertoParaTeste(List<ConfiguracaoSaas> linhas, string chave, ValorSecao valor)
    {
        if (!valor.ManterAtual)
        {
            return valor.Texto;
        }
        if (DaTela(linhas, SecaoDe(chave)))
        {
            ConfiguracaoSaas? linha = linhas.FirstOrDefault(l => l.Chave == chave);
            if (linha == null)
            {
                return "";
            }
            return Aberto(linha);
        }
        return _configuracao[chave] ?? "";
    }

    private string Aberto(ConfiguracaoSaas linha)
    {
        if (!linha.Protegido || linha.Valor == "")
        {
            return linha.Valor;
        }
        try
        {
            return _protetor.Revelar(linha.Valor);
        }
        catch (CryptographicException erro)
        {
            _logger.LogError(erro, "Configurações do SaaS: {Chave} gravada não pôde ser aberta; informe de novo na tela", linha.Chave);
            return "";
        }
    }

    private Task<List<ConfiguracaoSaas>> LinhasAsync(CancellationToken cancelamento)
    {
        return _configuracoes.ConsultarSomenteLeitura().ToListAsync(cancelamento);
    }

    private static bool DaTela(List<ConfiguracaoSaas> linhas, string secao)
    {
        string prefixo = secao + ":";
        return linhas.Any(l => l.Chave.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase));
    }

    private static string SecaoDe(string chave)
    {
        return chave.Substring(0, chave.IndexOf(':'));
    }

    // O valor em vigor de uma chave comum: o da tela, se a seção foi salva; senão o do servidor; senão o padrão
    private string Valor(List<ConfiguracaoSaas> linhas, string chave, string padrao)
    {
        if (DaTela(linhas, SecaoDe(chave)))
        {
            ConfiguracaoSaas? linha = linhas.FirstOrDefault(l => l.Chave == chave);
            if (linha == null)
            {
                return padrao;
            }
            return linha.Valor;
        }
        string? doServidor = _configuracao[chave];
        if (string.IsNullOrWhiteSpace(doServidor))
        {
            return padrao;
        }
        return doServidor.Trim();
    }

    private bool SegredoInformado(List<ConfiguracaoSaas> linhas, string chave)
    {
        if (DaTela(linhas, SecaoDe(chave)))
        {
            ConfiguracaoSaas? linha = linhas.FirstOrDefault(l => l.Chave == chave);
            return linha != null && linha.Valor != "";
        }
        return !string.IsNullOrWhiteSpace(_configuracao[chave]);
    }

    private static void PreencherOrigem(ConfiguracaoSecaoDto dto, List<ConfiguracaoSaas> linhas, string secao)
    {
        string prefixo = secao + ":";
        List<ConfiguracaoSaas> daSecao = linhas.Where(l => l.Chave.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)).ToList();
        if (daSecao.Count > 0)
        {
            dto.Origem = OrigemTela;
            dto.AlteradaEm = daSecao.Max(l => l.AlteradaEm);
        }
        else if (dto.Configurada)
        {
            dto.Origem = OrigemServidor;
        }
        else
        {
            dto.Origem = OrigemNenhuma;
        }
    }

    // Endereço do webhook: o site do Previsio (Front:Url, sem o "#" das rotas) + a rota da API
    private string? UrlWebhook()
    {
        string site = (_configuracao["Front:Url"] ?? "").Trim();
        if (site.EndsWith("#"))
        {
            site = site.Substring(0, site.Length - 1);
        }
        site = site.TrimEnd('/');
        if (site == "")
        {
            return null;
        }
        return site + CaminhoWebhookAsaas;
    }

    private static bool EhProducao(string baseUrl)
    {
        return Igual(baseUrl.Trim().TrimEnd('/'), UrlAsaasProducao);
    }

    private static bool Igual(string a, string b)
    {
        return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static int Inteiro(string texto, int padrao)
    {
        int valor;
        if (int.TryParse(texto, NumberStyles.Integer, CultureInfo.InvariantCulture, out valor))
        {
            return valor;
        }
        return padrao;
    }

    private static bool Logico(string texto)
    {
        return string.Equals(texto.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    }

    private static bool UrlValida(string texto)
    {
        if (texto == "" || texto.Length > TamanhoMaximo)
        {
            return false;
        }
        Uri? uri;
        if (!Uri.TryCreate(texto, UriKind.Absolute, out uri))
        {
            return false;
        }
        return uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;
    }

    /// <summary>local@dominio.tld, sem espaços.</summary>
    public static bool EmailValido(string? texto)
    {
        string email = (texto ?? "").Trim();
        if (email == "" || email.Length > TamanhoMaximo || email.Any(char.IsWhiteSpace))
        {
            return false;
        }
        int arroba = email.IndexOf('@');
        if (arroba <= 0 || arroba != email.LastIndexOf('@'))
        {
            return false;
        }
        string dominio = email.Substring(arroba + 1);
        return dominio.Contains('.') && !dominio.StartsWith('.') && !dominio.EndsWith('.');
    }

    private static Resultado<Dictionary<string, ValorSecao>> Invalido(string mensagem)
    {
        return Resultado<Dictionary<string, ValorSecao>>.Invalido(mensagem);
    }

    // Um valor da seção antes de gravar: comum, segredo digitado, ou "manter o segredo atual"
    private sealed class ValorSecao
    {
        public string Texto { get; private set; } = "";
        public bool EhSegredo { get; private set; }
        public bool ManterAtual { get; private set; }

        public static ValorSecao Comum(string texto)
        {
            var valor = new ValorSecao();
            valor.Texto = texto;
            return valor;
        }

        public static ValorSecao Segredo(string texto)
        {
            var valor = new ValorSecao();
            valor.Texto = texto;
            valor.EhSegredo = true;
            return valor;
        }

        public static ValorSecao Manter()
        {
            var valor = new ValorSecao();
            valor.EhSegredo = true;
            valor.ManterAtual = true;
            return valor;
        }
    }
}
