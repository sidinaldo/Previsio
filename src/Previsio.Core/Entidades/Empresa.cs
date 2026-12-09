namespace Previsio.Core.Entidades;

/// <summary>
/// Cada CNPJ do cliente. Cada empresa tem a sua própria conta no ERP (hoje, o Bling).
/// </summary>
public class Empresa : ICaixaEmail
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }

    // Só na rede BPO: o cliente final dono deste CNPJ. Nulo = do próprio BPO ("Sem cliente final")
    public int? ClienteFinalId { get; set; }
    public ClienteFinal? ClienteFinal { get; set; }

    public string Nome { get; set; } = "";
    public string Cnpj { get; set; } = "";

    // LEGADO e opcional: caixa de e-mail própria da empresa lida por IMAP. Vazia: as notas dela chegam
    // pela SEFAZ, pela caixa do Previsio ou pela caixa legada da rede.
    // Com caixa própria, as duas são lidas; a nota vai para a empresa pelo CNPJ do destinatário.
    public string ImapHost { get; set; } = "";
    public int ImapPorta { get; set; } = 993;
    public bool ImapSsl { get; set; } = true;
    public string ImapUsuario { get; set; } = "";
    public string ImapSenhaProtegida { get; set; } = "";
    public long? ImapUidValidity { get; set; }
    public long? ImapUltimoUid { get; set; }
    public DateTime? ImapUltimaConexaoEm { get; set; }
    public DateTime? ImapUltimaFalhaConexaoEm { get; set; }
    public string? ImapUltimoErroConexao { get; set; }

    // Saldo bancário da empresa numa data, informado pela rede: é o ponto de partida do saldo acumulado
    // do painel e da projeção do Dossiê. Pode ser negativo (conta no cheque especial).
    // Nulo = não informado: a projeção parte de zero e as telas avisam; o Previsio não inventa valor.
    public decimal? SaldoInicial { get; set; }
    // Data a que o saldo se refere (só a data). Preenchida junto com o saldo; padrão, o dia em que foi informado.
    public DateTime? SaldoInicialData { get; set; }

    public bool SaldoInicialInformado
    {
        get { return SaldoInicial.HasValue; }
    }

    // ERP desta empresa: define com qual integração as contas são lançadas e sincronizadas
    public TipoErp Erp { get; set; } = TipoErp.Bling;

    // Aplicativo privado criado dentro da conta do ERP desta empresa.
    // Vazio: usa o aplicativo da rede (Cliente) e, se a rede também não tiver, o global do Previsio.
    public string? ErpClientId { get; set; }
    public string? ErpClientSecretProtegido { get; set; }

    // Tokens OAuth do ERP (criptografados com Data Protection)
    public string? ErpAccessTokenProtegido { get; set; }
    public string? ErpRefreshTokenProtegido { get; set; }
    public DateTime? ErpTokenExpiraEm { get; set; }

    public DateTime? UltimaSincronizacaoEm { get; set; }

    // Certificado digital A1 (.pfx) da empresa, para buscar na SEFAZ o XML das notas que chegam só em PDF.
    // O arquivo e a senha ficam criptografados com Data Protection.
    public string? CertificadoPfxProtegido { get; set; }
    public string? CertificadoSenhaProtegida { get; set; }
    public string? CertificadoTitular { get; set; }
    public DateTime? CertificadoValidoAte { get; set; }
    // Sigla da UF da empresa (SP, RN...), exigida pela SEFAZ na consulta
    public string? Uf { get; set; }

    // Busca completa na SEFAZ (distribuição por NSU): toda NF-e emitida contra o CNPJ, mesmo a que
    // não chega por e-mail. Liga sozinha quando há certificado (da empresa ou da matriz); dá para desligar.
    public bool SefazBuscaAtiva { get; set; } = true;
    // Último NSU lido; nulo = a busca ainda não começou (a primeira pula o histórico)
    public string? SefazUltimoNsu { get; set; }
    // Antes disso a SEFAZ não é consultada (ela bloqueia por 1 hora quem consulta sem nada novo)
    public DateTime? SefazProximaBuscaEm { get; set; }
    public DateTime? SefazUltimaBuscaEm { get; set; }
    // Resultado da última busca, para a tela ("3 notas novas", "certificado vencido"...)
    public string? SefazSituacao { get; set; }
    // O que impediu a última busca (ProblemaSefaz); nulo = a última busca deu certo
    public string? SefazProblema { get; set; }

    public bool Ativo { get; set; } = true;

    public bool ErpConectado
    {
        get { return !string.IsNullOrEmpty(ErpRefreshTokenProtegido); }
    }

    public bool TemCertificado
    {
        get { return !string.IsNullOrEmpty(CertificadoPfxProtegido) && !string.IsNullOrEmpty(CertificadoSenhaProtegida); }
    }

    public bool TemEmailProprio
    {
        get { return !string.IsNullOrWhiteSpace(ImapHost) && !string.IsNullOrWhiteSpace(ImapUsuario); }
    }
}
