using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Dtos;
using Previsio.Infra.Email;

namespace Previsio.Infra.Configuracao;

/// <summary>
/// Testes da tela "Configurações do SaaS" com os dados digitados: manda um e-mail de teste, confere a
/// chave do Asaas (consulta de clientes, só leitura) e o estado da instância na Evolution API.
/// Nada é gravado; a recusa vira uma frase para a tela e o detalhe vai para o log.
/// </summary>
public class TesteServicosSaas : ITesteServicosSaas
{
    public const int SegundosLimite = 15;

    private readonly HttpClient _http;
    private readonly ILogger<TesteServicosSaas> _logger;

    public TesteServicosSaas(HttpClient http, ILogger<TesteServicosSaas> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<ResultadoTesteEmailDto> EnviarEmailTesteAsync(DadosSmtpDto servidor, string para, CancellationToken cancelamento)
    {
        var opcoes = new SmtpOptions();
        opcoes.Host = servidor.Host;
        opcoes.Porta = servidor.Porta;
        opcoes.Ssl = servidor.Ssl;
        opcoes.Usuario = servidor.Usuario;
        opcoes.Senha = servidor.Senha ?? "";
        opcoes.Remetente = servidor.Remetente;
        opcoes.NomeRemetente = servidor.NomeRemetente;

        var mensagem = new MensagemEmail();
        mensagem.Para = para;
        mensagem.Assunto = "Previsio: teste do e-mail de saída";
        mensagem.Texto = "Este é um e-mail de teste da tela Configurações do SaaS. Se chegou, o envio do Previsio está funcionando.";
        mensagem.Html = "<p>Este é um e-mail de teste da tela <strong>Configurações do SaaS</strong>.</p>"
            + "<p>Se chegou, o envio do Previsio está funcionando.</p>";

        var resposta = new ResultadoTesteEmailDto();
        try
        {
            await EnvioEmailSmtp.EnviarPorAsync(opcoes, mensagem, cancelamento);
            resposta.Conectou = true;
            resposta.Mensagem = "E-mail de teste enviado para " + para + ". Confira a caixa de entrada (e o spam).";
        }
        catch (OperationCanceledException)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            resposta.Mensagem = "O servidor " + opcoes.Host + " não respondeu a tempo. Confira o servidor e a porta.";
        }
        catch (AuthenticationException erro)
        {
            _logger.LogWarning(erro, "Teste do SMTP: usuário ou senha recusados");
            resposta.Mensagem = "O servidor recusou o usuário ou a senha. No Gmail, use uma senha de app, não a senha normal da conta.";
        }
        catch (SslHandshakeException erro)
        {
            _logger.LogWarning(erro, "Teste do SMTP: falha no SSL");
            resposta.Mensagem = "Falhou a conexão segura com " + opcoes.Host + ":" + opcoes.Porta + ". A porta 465 usa SSL; a 587 usa STARTTLS (SSL desmarcado).";
        }
        catch (SocketException erro)
        {
            _logger.LogWarning(erro, "Teste do SMTP: sem conexão");
            resposta.Mensagem = "Não foi possível conectar a " + opcoes.Host + ":" + opcoes.Porta + ". Confira o servidor e a porta.";
        }
        catch (SmtpCommandException erro)
        {
            _logger.LogWarning(erro, "Teste do SMTP: comando recusado ({Status})", erro.StatusCode);
            resposta.Mensagem = "O servidor recusou o envio: " + erro.Message;
        }
        catch (Exception erro)
        {
            _logger.LogWarning(erro, "Teste do SMTP: falha");
            resposta.Mensagem = "Não foi possível enviar o e-mail de teste: " + erro.Message;
        }
        return resposta;
    }

    public async Task<ResultadoTesteEmailDto> TestarAsaasAsync(string baseUrl, string apiKey, CancellationToken cancelamento)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, baseUrl.TrimEnd('/') + "/v3/customers?limit=1");
        pedido.Headers.Add("access_token", apiKey);
        pedido.Headers.Add("User-Agent", "Previsio");

        var resposta = new ResultadoTesteEmailDto();
        HttpStatusCode? status = await EnviarAsync(pedido, "Asaas", cancelamento);
        if (status == null)
        {
            resposta.Mensagem = "O Asaas não respondeu agora. Tente de novo em instantes.";
            return resposta;
        }
        if (status == HttpStatusCode.OK)
        {
            resposta.Conectou = true;
            resposta.Mensagem = "Chave aceita pelo Asaas (" + Ambiente(baseUrl) + ").";
            return resposta;
        }
        if (status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden)
        {
            resposta.Mensagem = "O Asaas recusou a chave. Confira se ela é do ambiente escolhido (" + Ambiente(baseUrl) + ").";
            return resposta;
        }
        resposta.Mensagem = "O Asaas respondeu com erro " + (int)status.Value + ".";
        return resposta;
    }

    public async Task<ResultadoTesteEmailDto> TestarWhatsAppAsync(string baseUrl, string apiKey, string instancia, CancellationToken cancelamento)
    {
        string endereco = baseUrl.TrimEnd('/') + "/instance/connectionState/" + Uri.EscapeDataString(instancia);
        using var pedido = new HttpRequestMessage(HttpMethod.Get, endereco);
        pedido.Headers.Add("apikey", apiKey);

        var resposta = new ResultadoTesteEmailDto();
        string corpo = "";
        HttpStatusCode? status = await EnviarAsync(pedido, "Evolution", cancelamento, texto => corpo = texto);
        if (status == null)
        {
            resposta.Mensagem = "A Evolution API não respondeu em " + baseUrl + ". Confira o endereço.";
            return resposta;
        }
        if (status == HttpStatusCode.Unauthorized || status == HttpStatusCode.Forbidden)
        {
            resposta.Mensagem = "A Evolution API recusou a chave (AUTHENTICATION_API_KEY).";
            return resposta;
        }
        if (status == HttpStatusCode.NotFound)
        {
            resposta.Mensagem = "A instância \"" + instancia + "\" não existe nessa Evolution API.";
            return resposta;
        }
        if (status != HttpStatusCode.OK)
        {
            resposta.Mensagem = "A Evolution API respondeu com erro " + (int)status.Value + ".";
            return resposta;
        }
        string estado = EstadoDaInstancia(corpo);
        if (estado == "open")
        {
            resposta.Conectou = true;
            resposta.Mensagem = "Conectado: a instância \"" + instancia + "\" está com o WhatsApp aberto.";
            return resposta;
        }
        if (estado == "")
        {
            resposta.Mensagem = "A Evolution API respondeu, mas não disse o estado da instância \"" + instancia + "\".";
            return resposta;
        }
        resposta.Mensagem = "A instância \"" + instancia + "\" existe, mas o WhatsApp está \"" + estado
            + "\". Conecte o número na Evolution (QR code) antes de usar.";
        return resposta;
    }

    // Envia com limite de tempo; nulo quando o serviço não respondeu
    private async Task<HttpStatusCode?> EnviarAsync(
        HttpRequestMessage pedido, string servico, CancellationToken cancelamento, Action<string>? lerCorpo = null)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancelamento);
        limite.CancelAfter(TimeSpan.FromSeconds(SegundosLimite));
        try
        {
            using HttpResponseMessage resposta = await _http.SendAsync(pedido, limite.Token);
            if (lerCorpo != null)
            {
                lerCorpo(await resposta.Content.ReadAsStringAsync(limite.Token));
            }
            return resposta.StatusCode;
        }
        catch (OperationCanceledException)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            _logger.LogWarning("Teste do {Servico}: sem resposta em {Segundos} s", servico, SegundosLimite);
            return null;
        }
        catch (HttpRequestException erro)
        {
            _logger.LogWarning(erro, "Teste do {Servico}: sem resposta", servico);
            return null;
        }
    }

    // { "instance": { "state": "open" } } (Evolution v2) ou { "state": "open" }
    public static string EstadoDaInstancia(string corpo)
    {
        try
        {
            using JsonDocument documento = JsonDocument.Parse(corpo);
            JsonElement raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
            {
                return "";
            }
            JsonElement instancia;
            if (raiz.TryGetProperty("instance", out instancia) && instancia.ValueKind == JsonValueKind.Object)
            {
                raiz = instancia;
            }
            JsonElement estado;
            if (raiz.TryGetProperty("state", out estado) && estado.ValueKind == JsonValueKind.String)
            {
                return estado.GetString() ?? "";
            }
            return "";
        }
        catch (JsonException)
        {
            return "";
        }
    }

    private static string Ambiente(string baseUrl)
    {
        if (baseUrl.Contains("sandbox", StringComparison.OrdinalIgnoreCase))
        {
            return "sandbox";
        }
        return "produção";
    }
}
