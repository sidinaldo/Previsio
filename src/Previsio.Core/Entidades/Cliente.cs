namespace Previsio.Core.Entidades;

/// <summary>
/// Cliente do Previsio (tenant, a rede). Ex.: o grupo de autopeças com 5 CNPJs.
/// </summary>
public class Cliente : ICaixaEmail
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";

    // Código aleatório do endereço de encaminhamento da rede na caixa única do Previsio
    // (notas+<código>@...). O cliente só encaminha os e-mails para lá: nenhuma senha dele é pedida.
    public string? CodigoEncaminhamento { get; set; }

    // LEGADO e opcional: caixa de e-mail da própria rede lida por IMAP (quem já configurou continua
    // funcionando; o cadastro novo não pede). As notas chegam pela SEFAZ e pela caixa do Previsio.
    public string ImapHost { get; set; } = "";
    public int ImapPorta { get; set; } = 993;
    public bool ImapSsl { get; set; } = true;
    public string ImapUsuario { get; set; } = "";
    public string ImapSenhaProtegida { get; set; } = "";

    // Controle de leitura independente de "lido/não lido": UIDVALIDITY da caixa de entrada
    // e UID do último e-mail já processado (nulos até a primeira leitura)
    public long? ImapUidValidity { get; set; }
    public long? ImapUltimoUid { get; set; }
    public DateTime? ImapUltimaConexaoEm { get; set; }
    public DateTime? ImapUltimaFalhaConexaoEm { get; set; }
    public string? ImapUltimoErroConexao { get; set; }

    // Aplicativo privado do ERP da rede: vale para as empresas que não têm um próprio.
    // Vazio: as empresas sem aplicativo próprio usam o aplicativo global do Previsio (appsettings).
    public string? ErpClientId { get; set; }
    public string? ErpClientSecretProtegido { get; set; }

    // Resumo semanal por e-mail para os usuários da rede. Dia da semana como DayOfWeek (0 = domingo) ou 7 = todo dia útil
    // e hora cheia no horário de Brasília. EnviadoEm evita mandar duas vezes no mesmo dia.
    public bool ResumoSemanalAtivo { get; set; } = true;
    public int ResumoSemanalDia { get; set; } = (int)DayOfWeek.Monday;
    public int ResumoSemanalHora { get; set; } = 7;
    public DateTime? ResumoSemanalEnviadoEm { get; set; }

    // Contas vencidas: viram aviso depois de N dias de atraso (1 = no dia seguinte ao vencimento).
    // Alerta diário: e-mail com as contas que vencem hoje e amanhã, na hora escolhida (Brasília).
    public int AvisoVencidasDias { get; set; } = 1;
    public bool AlertaVencimentosAtivo { get; set; } = true;
    public int AlertaVencimentosHora { get; set; } = 7;
    public DateTime? AlertaVencimentosEnviadoEm { get; set; }

    // WhatsApp: canal a mais, com liga/desliga próprio. O alerta usa a mesma hora do e-mail
    // (AlertaVencimentosHora) e vai também "Antecedência" dias antes (1, 3 ou 7);
    // o resumo usa o dia e a hora do resumo semanal. Desligados por padrão.
    public bool WhatsAppAlertaAtivo { get; set; }
    public int WhatsAppAntecedenciaDias { get; set; } = 1;
    public bool WhatsAppResumoAtivo { get; set; }

    // Conferência com o ERP: antes de lançar, procura a conta já lançada à mão (mesmo fornecedor,
    // vencimento e valor, com as tolerâncias); e fecha sozinhas as notas pendentes encontradas lá.
    public bool ConferirErpAntesDeLancar { get; set; } = true;

    // Fluxo de caixa: traz as contas a receber do ERP e mostra entradas × saídas no painel.
    // Desligado para quem não lança as vendas no ERP (as entradas ficariam zeradas).
    public bool MostrarFluxoCaixa { get; set; } = true;

    // Realizado × previsto: categoria com desvio acima deste percentual fica em destaque (1 a 100)
    public int LimiteDesvioPercentual { get; set; } = 10;

    // Categoria (nome) das notas de fornecedor sem regra e sem histórico no ERP; vazio = sem categoria
    public string? CategoriaPadrao { get; set; }
    // Forma de pagamento (nome) das notas de fornecedor sem regra, sem histórico e sem tipo útil no XML;
    // vazio = a automática do appsettings (FormasPagamento:PadraoAutomatico)
    public string? FormaPagamentoPadrao { get; set; }
    public bool ConferenciaExigeNumeroNota { get; set; }
    public decimal ConferenciaToleranciaValor { get; set; } = 0.10m;
    public int ConferenciaToleranciaDias { get; set; }
    public bool ConferenciaFecharPendentes { get; set; } = true;

    // Teste grátis: termina no início do dia seguinte ao último dia (UTC). Acabado o teste sem contratar,
    // o Previsio para de ler e-mails e lançar no ERP; os usuários continuam vendo os dados.
    public SituacaoContrato Contrato { get; set; } = SituacaoContrato.Contratado;
    public DateTime? TesteTerminaEm { get; set; }
    public DateTime? TesteAvisoFinalEnviadoEm { get; set; }
    public DateTime? TesteAvisoEncerradoEnviadoEm { get; set; }
    public DateTime? ContratadoEm { get; set; }

    // Plano da rede (limites de CNPJs, usuários e clientes finais). Nulo = teste grátis, sem limites
    public int? PlanoId { get; set; }
    public Plano? Plano { get; set; }

    // Quando a cobrança tirou a rede dos jobs (inadimplente além da tolerância, ou cancelada e
    // com o período pago encerrado). Nulo = não bloqueada. Os dados nunca são apagados
    public DateTime? CobrancaBloqueadaEm { get; set; }
    // "Inadimplente" ou "Cancelada" (MotivoBloqueio), para o aviso no painel
    public string? CobrancaBloqueioMotivo { get; set; }

    // Modo BPO: a rede é um escritório que atende vários clientes finais, cada um com os próprios CNPJs.
    // Só o admin da Soft.IO liga
    public bool EhBpo { get; set; }

    // Fila do dia da equipe do BPO: tipos de pendência que não entram (nomes de TipoItemFila separados por
    // vírgula; nulo = entram todos), até quantos dias à frente mostra as contas a pagar, com quantos dias
    // avisa do certificado A1 e se ela é a primeira tela depois do login
    public string? FilaTiposDesligados { get; set; }
    public int FilaDiasContas { get; set; } = 1;
    public int FilaDiasCertificado { get; set; } = 30;
    public bool FilaTelaInicial { get; set; }

    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Empresa> Empresas { get; set; } = new List<Empresa>();
    public List<ClienteFinal> ClientesFinais { get; set; } = new List<ClienteFinal>();
}
