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
    // Endereço para encaminhar as notas à caixa do Previsio (notas+código@...); nulo com a caixa desligada.
    // Os campos Imap* são da caixa LEGADA da própria rede (opcional).
    public string? EnderecoNotas { get; set; }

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

    // Plano da rede (nulo = teste grátis, sem limites)
    public int? PlanoId { get; set; }
    public string? PlanoNome { get; set; }
    // Por que a rede parou de ser processada: "TesteEncerrado", "Inadimplente" ou "Cancelada"; nulo = processando
    public string? Bloqueio { get; set; }
    public DateTime? BloqueadaDesde { get; set; }
    // Até quando o acesso de leitura é garantido (bloqueio + Cobranca:DiasSomenteLeitura); depois só o admin
    // é avisado de que pode excluir. Nada é apagado automaticamente
    public DateTime? SomenteLeituraAte { get; set; }
    public bool ExclusaoLiberada { get; set; }
    // Uso acima do limite do plano (as empresas, usuários ou clientes finais que já existem continuam; novos são recusados)
    public string? AvisoLimite { get; set; }
}
