using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;

namespace Previsio.Infra.WhatsApp;

/// <summary>
/// Envio de texto pela Evolution API, no mesmo padrão do cliente da Nexora: confere o número em
/// chat/whatsappNumbers (resolve o nono dígito) e manda em message/sendText. Erros saem como
/// EnvioWhatsAppException com uma frase para a tela; o detalhe técnico fica no log.
/// </summary>
public class EnvioWhatsAppEvolution : IEnvioWhatsApp
{
    public const string MensagemSemResposta = "O WhatsApp do Previsio não respondeu agora. Tente de novo em alguns minutos.";
    public const string MensagemSemWhatsApp = "Este número não tem WhatsApp. Confira o cadastro.";

    private readonly HttpClient _http;
    // Lido a cada uso: a tela "Configurações do SaaS" muda o WhatsApp sem reiniciar a API
    private readonly IOptionsMonitor<WhatsAppOptions> _opcoes;
    private readonly ILogger<EnvioWhatsAppEvolution> _logger;

    public EnvioWhatsAppEvolution(HttpClient http, IOptionsMonitor<WhatsAppOptions> opcoes, ILogger<EnvioWhatsAppEvolution> logger)
    {
        _http = http;
        _opcoes = opcoes;
        _logger = logger;
    }

    public bool Configurado
    {
        get { return _opcoes.CurrentValue.Completo; }
    }

    public async Task EnviarTextoAsync(string telefone, string texto, CancellationToken cancelamento)
    {
        if (!Configurado)
        {
            throw new EnvioWhatsAppException("O envio por WhatsApp não está configurado (Administração › Configurações do SaaS).");
        }
        string instancia = Uri.EscapeDataString(_opcoes.CurrentValue.Instancia);
        string numero = await ResolverNumeroAsync(instancia, telefone, cancelamento);

        HttpResponseMessage resposta;
        string corpo;
        try
        {
            resposta = await _http.PostAsJsonAsync("message/sendText/" + instancia, new { number = numero, text = texto }, cancelamento);
            corpo = await resposta.Content.ReadAsStringAsync(cancelamento);
        }
        catch (OperationCanceledException)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            _logger.LogWarning("A Evolution não respondeu ao envio (tempo esgotado).");
            throw new EnvioWhatsAppException(MensagemSemResposta);
        }
        catch (HttpRequestException erro)
        {
            _logger.LogWarning(erro, "A Evolution não respondeu ao envio.");
            throw new EnvioWhatsAppException(MensagemSemResposta);
        }

        if (!resposta.IsSuccessStatusCode)
        {
            _logger.LogWarning("A Evolution recusou o envio: {Codigo} {Corpo}", (int)resposta.StatusCode, corpo);
            throw new EnvioWhatsAppException("O WhatsApp recusou o envio (erro " + (int)resposta.StatusCode + ").");
        }
    }

    // Pergunta à Evolution o número real (com ou sem o nono dígito). Número sem WhatsApp é erro claro;
    // se a conferência em si não der, tenta o número como está
    private async Task<string> ResolverNumeroAsync(string instancia, string telefone, CancellationToken cancelamento)
    {
        HttpResponseMessage resposta;
        string corpo;
        try
        {
            resposta = await _http.PostAsJsonAsync("chat/whatsappNumbers/" + instancia, new { numbers = new[] { telefone } }, cancelamento);
            corpo = await resposta.Content.ReadAsStringAsync(cancelamento);
        }
        catch (OperationCanceledException)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            throw new EnvioWhatsAppException(MensagemSemResposta);
        }
        catch (HttpRequestException erro)
        {
            _logger.LogWarning(erro, "A Evolution não respondeu à conferência do número.");
            throw new EnvioWhatsAppException(MensagemSemResposta);
        }

        if (!resposta.IsSuccessStatusCode)
        {
            return telefone;
        }
        bool? existe;
        string? numeroReal;
        LerConferencia(corpo, out existe, out numeroReal);
        if (existe == false)
        {
            throw new EnvioWhatsAppException(MensagemSemWhatsApp);
        }
        if (string.IsNullOrEmpty(numeroReal))
        {
            return telefone;
        }
        return numeroReal;
    }

    // [{ "exists": true, "jid": "558494281968@s.whatsapp.net", "number": "5584994281968" }]
    public static void LerConferencia(string json, out bool? existe, out string? numeroReal)
    {
        existe = null;
        numeroReal = null;
        try
        {
            using JsonDocument documento = JsonDocument.Parse(json);
            if (documento.RootElement.ValueKind != JsonValueKind.Array || documento.RootElement.GetArrayLength() == 0)
            {
                return;
            }
            JsonElement item = documento.RootElement[0];
            JsonElement valor;
            if (item.TryGetProperty("exists", out valor))
            {
                existe = valor.ValueKind == JsonValueKind.True;
            }
            if (item.TryGetProperty("jid", out valor) && valor.ValueKind == JsonValueKind.String)
            {
                string jid = valor.GetString() ?? "";
                numeroReal = jid.Split('@')[0];
            }
        }
        catch (JsonException)
        {
            existe = null;
            numeroReal = null;
        }
    }
}
