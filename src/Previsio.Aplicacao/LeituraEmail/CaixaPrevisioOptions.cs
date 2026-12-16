namespace Previsio.Aplicacao.LeituraEmail;

/// <summary>
/// Seção "CaixaPrevisio": a caixa única do Previsio (servidor da Soft.IO) para onde os clientes
/// encaminham as notas. Vazia = desligada (as notas chegam pela SEFAZ e pelas caixas legadas).
/// Os e-mails chegam por dois caminhos, juntos ou não: a leitura IMAP da caixa (o servidor precisa aceitar
/// o "+" no endereço, notas+código@..., e entregar na mesma caixa) e o Email Worker do Cloudflare, que
/// entrega cada e-mail na API com o token de entrada.
/// </summary>
public class CaixaPrevisioOptions
{
    public const string Secao = "CaixaPrevisio";

    // Endereço base, ex.: notas@previsio.softioconsultoria.com.br
    public string Endereco { get; set; } = "";
    public string Host { get; set; } = "";
    public int Porta { get; set; } = 993;
    public bool Ssl { get; set; } = true;
    public string Usuario { get; set; } = "";
    public string Senha { get; set; } = "";
    // Token do Email Worker na configuração do servidor (CaixaPrevisio:TokenEntrada); a tela grava o dela protegido
    public string TokenEntrada { get; set; } = "";
    // Há token de entrada em vigor: marcado ao montar a configuração em vigor, que nunca leva o token
    public bool RecebePeloWorker { get; set; }

    /// <summary>Endereço, servidor e usuário preenchidos: o job lê a caixa por IMAP.</summary>
    public bool LeImap
    {
        get
        {
            return Arroba() > 0 && Host.Trim() != "" && Usuario.Trim() != "";
        }
    }

    /// <summary>Endereço preenchido e ao menos um caminho de entrada (IMAP ou Email Worker).</summary>
    public bool Configurada
    {
        get
        {
            return Arroba() > 0 && (LeImap || RecebePeloWorker);
        }
    }

    /// <summary>notas+código@domínio; nulo sem a caixa configurada ou sem código.</summary>
    public string? EnderecoDaRede(string? codigo)
    {
        if (!Configurada || string.IsNullOrEmpty(codigo))
        {
            return null;
        }
        string endereco = Endereco.Trim().ToLowerInvariant();
        int arroba = endereco.IndexOf('@');
        return endereco.Substring(0, arroba) + "+" + codigo + endereco.Substring(arroba);
    }

    /// <summary>
    /// O código da rede num endereço que chegou (notas+código@domínio, sem diferenciar maiúsculas);
    /// nulo quando o endereço não é da caixa do Previsio ou não tem código.
    /// </summary>
    public string? CodigoDoEndereco(string? recebido)
    {
        if (!Configurada || string.IsNullOrWhiteSpace(recebido))
        {
            return null;
        }
        string endereco = recebido.Trim().Trim('<', '>').ToLowerInvariant();
        string enderecoBase = Endereco.Trim().ToLowerInvariant();
        int arrobaBase = enderecoBase.IndexOf('@');
        string local = enderecoBase.Substring(0, arrobaBase);
        string dominio = enderecoBase.Substring(arrobaBase);
        if (!endereco.EndsWith(dominio))
        {
            return null;
        }
        string prefixo = local + "+";
        string localRecebido = endereco.Substring(0, endereco.Length - dominio.Length);
        if (!localRecebido.StartsWith(prefixo))
        {
            return null;
        }
        string codigo = localRecebido.Substring(prefixo.Length);
        if (!CodigoEncaminhamento.Valido(codigo))
        {
            return null;
        }
        return codigo;
    }

    private int Arroba()
    {
        return Endereco.Trim().IndexOf('@');
    }
}
