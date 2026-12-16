using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Cobranca;

namespace Previsio.Infra.Cobranca;

/// <summary>
/// Asaas (API v3): cliente, assinatura mensal com billingType UNDEFINED (o pagador escolhe Pix, boleto
/// ou cartão na página da fatura do Asaas) e leitura do webhook. Nenhum dado de cartão passa pelo Previsio.
/// </summary>
public class GatewayAsaas : IGatewayCobranca
{
    private readonly HttpClient _http;
    // Lido a cada uso: a tela "Configurações do SaaS" muda o Asaas sem reiniciar a API
    private readonly IOptionsMonitor<AsaasOptions> _opcoes;
    private readonly ILogger<GatewayAsaas> _logger;

    public GatewayAsaas(HttpClient http, IOptionsMonitor<AsaasOptions> opcoes, ILogger<GatewayAsaas> logger)
    {
        _http = http;
        _opcoes = opcoes;
        _logger = logger;
    }

    public bool Configurado
    {
        get { return !string.IsNullOrWhiteSpace(_opcoes.CurrentValue.ApiKey); }
    }

    public async Task<string> CriarClienteAsync(string nome, string documento, string email, string referencia, CancellationToken cancelamento)
    {
        var corpo = new Dictionary<string, object>();
        corpo["name"] = nome;
        corpo["cpfCnpj"] = documento;
        corpo["email"] = email;
        corpo["externalReference"] = referencia;
        corpo["notificationDisabled"] = false;
        return await EnviarAsync(HttpMethod.Post, "/v3/customers", corpo, cancelamento);
    }

    public async Task<string> CriarAssinaturaAsync(
        string clienteGatewayId, decimal valor, DateTime primeiroVencimento, string descricao, string referencia,
        CancellationToken cancelamento)
    {
        var corpo = new Dictionary<string, object>();
        corpo["customer"] = clienteGatewayId;
        corpo["billingType"] = "UNDEFINED";
        corpo["value"] = valor;
        corpo["nextDueDate"] = primeiroVencimento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        corpo["cycle"] = "MONTHLY";
        corpo["description"] = descricao;
        corpo["externalReference"] = referencia;
        return await EnviarAsync(HttpMethod.Post, "/v3/subscriptions", corpo, cancelamento);
    }

    public async Task CancelarAssinaturaAsync(string assinaturaGatewayId, CancellationToken cancelamento)
    {
        await EnviarAsync(HttpMethod.Delete, "/v3/subscriptions/" + Uri.EscapeDataString(assinaturaGatewayId), null, cancelamento);
    }

    public bool TokenWebhookValido(string? token)
    {
        string configurado = _opcoes.CurrentValue.WebhookToken;
        if (string.IsNullOrEmpty(configurado) || string.IsNullOrEmpty(token))
        {
            return false;
        }
        byte[] esperado = Encoding.UTF8.GetBytes(configurado);
        byte[] recebido = Encoding.UTF8.GetBytes(token);
        return CryptographicOperations.FixedTimeEquals(esperado, recebido);
    }

    public EventoCobranca? LerEvento(string corpo)
    {
        return Ler(corpo);
    }

    /// <summary>Corpo do webhook do Asaas no formato neutro; nulo quando não é um evento.</summary>
    public static EventoCobranca? Ler(string corpo)
    {
        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(corpo);
        }
        catch (JsonException)
        {
            return null;
        }
        using (documento)
        {
            JsonElement raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            string? nome = Texto(raiz, "event");
            if (string.IsNullOrEmpty(nome))
            {
                return null;
            }
            var evento = new EventoCobranca();
            evento.Nome = nome;
            evento.Tipo = Tipo(nome);
            string? id = Texto(raiz, "id");
            JsonElement pagamento;
            JsonElement assinatura;
            if (raiz.TryGetProperty("payment", out pagamento) && pagamento.ValueKind == JsonValueKind.Object)
            {
                evento.CobrancaGatewayId = Texto(pagamento, "id");
                evento.AssinaturaGatewayId = Texto(pagamento, "subscription");
                evento.Valor = Numero(pagamento, "value");
                evento.Vencimento = Data(pagamento, "dueDate");
                evento.PagaEm = Data(pagamento, "paymentDate");
                if (!evento.PagaEm.HasValue)
                {
                    evento.PagaEm = Data(pagamento, "clientPaymentDate");
                }
                evento.LinkPagamento = Texto(pagamento, "invoiceUrl");
            }
            else if (raiz.TryGetProperty("subscription", out assinatura) && assinatura.ValueKind == JsonValueKind.Object)
            {
                evento.AssinaturaGatewayId = Texto(assinatura, "id");
            }
            // Webhooks antigos sem id do evento: evento + cobrança/assinatura identificam o reenvio
            if (string.IsNullOrEmpty(id))
            {
                id = nome + ":" + (evento.CobrancaGatewayId ?? evento.AssinaturaGatewayId ?? "");
            }
            evento.Id = id;
            return evento;
        }
    }

    /// <summary>Evento do Asaas para o tipo neutro; o que o Previsio não usa vira Outro (só registrado).</summary>
    public static TipoEventoCobranca Tipo(string evento)
    {
        if (evento == "PAYMENT_CREATED" || evento == "PAYMENT_UPDATED")
        {
            return TipoEventoCobranca.FaturaCriada;
        }
        if (evento == "PAYMENT_CONFIRMED" || evento == "PAYMENT_RECEIVED")
        {
            return TipoEventoCobranca.FaturaPaga;
        }
        if (evento == "PAYMENT_OVERDUE")
        {
            return TipoEventoCobranca.FaturaVencida;
        }
        if (evento == "PAYMENT_DELETED")
        {
            return TipoEventoCobranca.FaturaCancelada;
        }
        if (evento == "PAYMENT_REFUNDED")
        {
            return TipoEventoCobranca.FaturaEstornada;
        }
        if (evento == "SUBSCRIPTION_DELETED" || evento == "SUBSCRIPTION_INACTIVATED")
        {
            return TipoEventoCobranca.AssinaturaCancelada;
        }
        return TipoEventoCobranca.Outro;
    }

    private async Task<string> EnviarAsync(HttpMethod metodo, string caminho, Dictionary<string, object>? corpo, CancellationToken cancelamento)
    {
        if (!Configurado)
        {
            throw new GatewayCobrancaException(CobrancaService.MensagemSemGateway);
        }
        AsaasOptions opcoes = _opcoes.CurrentValue;
        using var pedido = new HttpRequestMessage(metodo, opcoes.BaseUrl.TrimEnd('/') + caminho);
        pedido.Headers.Add("access_token", opcoes.ApiKey);
        pedido.Headers.Add("User-Agent", "Previsio");
        if (corpo != null)
        {
            // Corpo com tamanho conhecido (Content-Length), não em partes
            pedido.Content = new StringContent(JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json");
        }
        HttpResponseMessage resposta;
        string texto;
        try
        {
            resposta = await _http.SendAsync(pedido, cancelamento);
            texto = await resposta.Content.ReadAsStringAsync(cancelamento);
        }
        catch (HttpRequestException erro)
        {
            throw new GatewayCobrancaException("O Asaas não respondeu. Tente de novo em instantes.", erro);
        }
        catch (TaskCanceledException erro)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            throw new GatewayCobrancaException("O Asaas não respondeu. Tente de novo em instantes.", erro);
        }
        using (resposta)
        {
            if (!resposta.IsSuccessStatusCode)
            {
                _logger.LogWarning("Asaas {Metodo} {Caminho} respondeu {Status}", metodo, caminho, (int)resposta.StatusCode);
                throw new GatewayCobrancaException(MensagemDeErro(texto, (int)resposta.StatusCode));
            }
            return IdDaResposta(texto);
        }
    }

    // { "errors": [ { "code": "...", "description": "..." } ] }
    public static string MensagemDeErro(string corpo, int status)
    {
        try
        {
            using JsonDocument documento = JsonDocument.Parse(corpo);
            JsonElement erros;
            if (documento.RootElement.ValueKind == JsonValueKind.Object
                && documento.RootElement.TryGetProperty("errors", out erros) && erros.ValueKind == JsonValueKind.Array)
            {
                var descricoes = new List<string>();
                foreach (JsonElement erro in erros.EnumerateArray())
                {
                    string? descricao = Texto(erro, "description");
                    if (!string.IsNullOrEmpty(descricao))
                    {
                        descricoes.Add(descricao);
                    }
                }
                if (descricoes.Count > 0)
                {
                    return "Asaas: " + string.Join(" ", descricoes);
                }
            }
        }
        catch (JsonException)
        {
        }
        if (status == 401)
        {
            return "Asaas recusou a chave de acesso (confira em Administração › Configurações do SaaS).";
        }
        return "Asaas recusou o pedido (HTTP " + status + ").";
    }

    private static string IdDaResposta(string corpo)
    {
        try
        {
            using JsonDocument documento = JsonDocument.Parse(corpo);
            if (documento.RootElement.ValueKind == JsonValueKind.Object)
            {
                string? id = Texto(documento.RootElement, "id");
                if (id != null)
                {
                    return id;
                }
            }
        }
        catch (JsonException)
        {
        }
        return "";
    }

    private static string? Texto(JsonElement objeto, string nome)
    {
        JsonElement valor;
        if (objeto.TryGetProperty(nome, out valor) && valor.ValueKind == JsonValueKind.String)
        {
            return valor.GetString();
        }
        return null;
    }

    private static decimal? Numero(JsonElement objeto, string nome)
    {
        JsonElement valor;
        if (objeto.TryGetProperty(nome, out valor) && valor.ValueKind == JsonValueKind.Number)
        {
            decimal numero;
            if (valor.TryGetDecimal(out numero))
            {
                return numero;
            }
        }
        return null;
    }

    private static DateTime? Data(JsonElement objeto, string nome)
    {
        string? texto = Texto(objeto, nome);
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }
        DateTime data;
        if (DateTime.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out data))
        {
            // Dia de Brasília, sem hora (coluna date)
            return DateTime.SpecifyKind(data, DateTimeKind.Unspecified);
        }
        return null;
    }
}
