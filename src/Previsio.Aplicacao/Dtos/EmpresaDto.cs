namespace Previsio.Aplicacao.Dtos;

public class EmpresaDto
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public string Cnpj { get; set; } = "";
    public bool ErpConectado { get; set; }
    // Nome do ERP desta empresa nas telas ("Bling")
    public string ErpNome { get; set; } = "";

    // Aplicativo privado do ERP desta empresa. O secret nunca é devolvido,
    // só se está cadastrado. Client ID vazio: usa o aplicativo global do Previsio.
    public string? ErpClientId { get; set; }
    public bool ErpClientSecretCadastrado { get; set; }

    // De onde vem o aplicativo do ERP em uso: "Empresa", "Rede" ou "Padrao"
    public string OrigemAplicativoErp { get; set; } = "";

    // Caixa de e-mail própria (opcional). A senha nunca é devolvida, só se está cadastrada.
    public bool EmailProprio { get; set; }
    public string ImapHost { get; set; } = "";
    public int ImapPorta { get; set; }
    public bool ImapSsl { get; set; }
    public string ImapUsuario { get; set; } = "";
    public bool ImapSenhaCadastrada { get; set; }
    public DateTime? UltimaSincronizacaoEm { get; set; }

    // Certificado digital A1 (para buscar na SEFAZ o XML das notas que chegam só em PDF).
    // O arquivo e a senha nunca saem da API.
    public bool CertificadoCadastrado { get; set; }
    public string? CertificadoTitular { get; set; }
    public DateTime? CertificadoValidoAte { get; set; }
    public string? Uf { get; set; }
    // Busca completa na SEFAZ: ligada, quando buscou pela última vez e o que aconteceu
    public bool SefazBuscaAtiva { get; set; }
    public DateTime? SefazUltimaBuscaEm { get; set; }
    public string? SefazSituacao { get; set; }

    public bool Ativo { get; set; }
    // Só na rede BPO: o cliente final dono do CNPJ (nulo = do próprio BPO). O nome vem quando a consulta inclui o cliente final
    public int? ClienteFinalId { get; set; }
    public string? ClienteFinalNome { get; set; }

    // Saldo bancário informado pela rede e a data a que se refere; nulo = não informado
    public decimal? SaldoInicial { get; set; }
    public DateTime? SaldoInicialData { get; set; }
    public bool SaldoInicialInformado { get; set; }
}
