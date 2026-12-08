namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Dados do cliente para as telas. A senha do IMAP nunca sai da API.
/// </summary>
public class ClienteDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string ImapHost { get; set; } = "";
    public int ImapPorta { get; set; }
    public bool ImapSsl { get; set; }
    public string ImapUsuario { get; set; } = "";

    // Aplicativo privado do Bling da rede. O secret nunca é devolvido, só se está cadastrado.
    public string? ErpClientId { get; set; }
    public bool ErpClientSecretCadastrado { get; set; }
    // Nome do ERP nas telas da rede ("Bling"; "ERP" quando as empresas usam ERPs diferentes)
    public string ErpNome { get; set; } = "";

    // "Contratado", "EmTeste" ou "TesteEncerrado"
    public string Contrato { get; set; } = "Contratado";
    // Último dia do teste grátis (data de Brasília) e quantos dias faltam contando hoje
    public DateTime? TesteUltimoDia { get; set; }
    public int? DiasRestantesTeste { get; set; }

    public bool Ativo { get; set; }
    // Modo BPO: a rede atende clientes finais. Só na lista do admin vem o uso (base da cobrança)
    public bool EhBpo { get; set; }
    public UsoBpoDto? UsoBpo { get; set; }
}
