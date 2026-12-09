namespace Previsio.Aplicacao.LeituraEmail;

/// <summary>
/// Seção "CaixaPrevisio": a caixa única do Previsio (servidor da Soft.IO) para onde os clientes
/// encaminham as notas. Vazia = desligada (as notas chegam pela SEFAZ e pelas caixas legadas).
/// O servidor precisa aceitar o "+" no endereço (notas+código@...) e entregar na mesma caixa.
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

    public bool Configurada
    {
        get
        {
            return Arroba() > 0 && Host.Trim() != "" && Usuario.Trim() != "";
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
