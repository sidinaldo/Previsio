using Previsio.Core.Abstracoes;
using Previsio.Aplicacao.WhatsApp;
using Previsio.Aplicacao.Abstracoes.Erp;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Bling;
using Previsio.Core.Entidades;
using Previsio.Core.Painel;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Infra.Seguranca;
using Previsio.Aplicacao.Abstracoes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Previsio.Core.NFe;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Bling;
using Previsio.Aplicacao.Categorias;
using Previsio.Aplicacao.FormasPagamento;
using Previsio.Aplicacao.Relatorios;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Falhas;
using Previsio.Aplicacao.Notas;
using Previsio.Aplicacao.Painel;
using Previsio.Aplicacao.Usuarios;
using Previsio.Aplicacao.Certificados;
using Previsio.Aplicacao.Saude;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Conferencia;
using Previsio.Aplicacao.Contas;
using Previsio.Aplicacao.Contratos;
using Previsio.Aplicacao.EmailsIgnorados;
using Previsio.Aplicacao.NotasSoPdf;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.Sincronizacao;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Aplicacao.Comum;

namespace Previsio.Tests.Apoio;

/// <summary>
/// Monta os serviços da API sobre o banco em memória, do mesmo jeito que o DI faz.
/// </summary>
public static class ServicosDeTeste
{
    public static AcessoEmpresaService Acesso(PrevisioDbContext db)
    {
        return new AcessoEmpresaService(new Repositorio<Empresa>(db));
    }

    public static ClientesService Clientes(PrevisioDbContext db, ProtetorSegredos protetor)
    {
        return new ClientesService(new Repositorio<Cliente>(db), new Repositorio<Empresa>(db), protetor);
    }

    public static EmpresasService Empresas(PrevisioDbContext db, ProtetorSegredos protetor, IEscopoDados? escopo = null)
    {
        return new EmpresasService(new Repositorio<Empresa>(db), new Repositorio<Cliente>(db), Acesso(db), protetor,
            escopo: escopo);
    }

    public static CertificadosService Certificados(PrevisioDbContext db, ProtetorSegredos protetor)
    {
        return CertificadosService(db, protetor, TimeProvider.System);
    }

    public static AutenticacaoService Autenticacao(PrevisioDbContext db)
    {
        return AutenticacaoService(db, new HashSenhaIdentity(), NullLogger<AutenticacaoService>.Instance);
    }

    public static UsuariosService Usuarios(PrevisioDbContext db)
    {
        return new UsuariosService(new Repositorio<Usuario>(db), new Repositorio<Cliente>(db), Autenticacao(db));
    }

    public static DossieService Dossie(PrevisioDbContext db, RelatoriosOptions? opcoes = null)
    {
        return new DossieService(
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<ContaReceberSincronizada>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<CategoriaFinanceira>(db),
            Painel(db),
            Options.Create(opcoes ?? new RelatoriosOptions()));
    }

    public static PainelService Painel(PrevisioDbContext db)
    {
        return new PainelService(
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<ContaReceberSincronizada>(db),
            new Repositorio<Cliente>(db),
            new Repositorio<CategoriaFinanceira>(db),
            new Repositorio<FormaPagamento>(db),
            new CalculadoraPainel(),
            Options.Create(new FormasPagamentoOptions()));
    }

    public static NotasService Notas(PrevisioDbContext db, IFilaJobs fila)
    {
        return new NotasService(new Repositorio<NotaFiscal>(db), fila, new Repositorio<ContaPagarSincronizada>(db), new Repositorio<CategoriaFinanceira>(db));
    }

    public static FalhasService Falhas(PrevisioDbContext db)
    {
        return new FalhasService(new Repositorio<FalhaProcessamento>(db));
    }

    public static BlingConexaoService ConexaoBling(
        PrevisioDbContext db, ProtetorSegredos protetor, IErp bling, IFilaJobs fila)
    {
        var tokens = TokenBlingService(bling, db, protetor, NullLogger<TokenBlingService>.Instance);
        return new BlingConexaoService(
            new Repositorio<Empresa>(db),
            Acesso(db),
            bling,
            tokens,
            fila,
            new ProtetorTemporario(new EphemeralDataProtectionProvider()),
            NullLogger<BlingConexaoService>.Instance);
    }

    // Serviços que usam repositórios: montam um Repositorio<T> por tabela sobre o mesmo contexto

    public static CertificadosService CertificadosService(
        PrevisioDbContext db,
        IProtetorSegredos protetor,
        TimeProvider relogio)
    {
        return new CertificadosService(
            new Repositorio<Empresa>(db),
            new Repositorio<NotaSoPdf>(db),
            protetor,
            relogio);
    }

    public static ContasPagarService ContasPagarService(
        PrevisioDbContext db,
        TimeProvider relogio,
        IOptions<SincronizacaoOptions> opcoes)
    {
        return new ContasPagarService(
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<ParcelaNota>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<CategoriaFinanceira>(db),
            new Repositorio<FormaPagamento>(db),
            relogio,
            opcoes,
            Options.Create(new FormasPagamentoOptions()));
    }

    public static ContasReceberService ContasReceberService(
        PrevisioDbContext db,
        TimeProvider relogio,
        IOptions<SincronizacaoOptions> opcoes)
    {
        return new ContasReceberService(
            new Repositorio<ContaReceberSincronizada>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<Cliente>(db),
            relogio,
            opcoes);
    }

    public static AutenticacaoService AutenticacaoService(
        PrevisioDbContext db,
        IHashSenha hasher,
        ILogger<AutenticacaoService> logger)
    {
        return new AutenticacaoService(
            new Repositorio<Usuario>(db),
            new Repositorio<Empresa>(db),
            hasher,
            logger);
    }

    public static RedefinicaoSenhaService RedefinicaoSenhaService(
        PrevisioDbContext db,
        AutenticacaoService autenticacao,
        IEnvioEmail email,
        IConfiguration configuracao,
        AmbienteAplicacao ambiente,
        TimeProvider relogio,
        ILogger<RedefinicaoSenhaService> logger)
    {
        return new RedefinicaoSenhaService(
            new Repositorio<Usuario>(db),
            autenticacao,
            email,
            configuracao,
            ambiente,
            relogio,
            logger);
    }

    public static ConfiguracaoConferenciaService ConfiguracaoConferenciaService(PrevisioDbContext db)
    {
        return new ConfiguracaoConferenciaService(
            new Repositorio<Cliente>(db));
    }

    public static ConferenciaBlingService ConferenciaBlingService(PrevisioDbContext db, IErp bling)
    {
        return new ConferenciaBlingService(
            new Repositorio<Cliente>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<ParcelaNota>(db),
            bling);
    }

    public static AlertaVencimentosService AlertaVencimentosService(
        PrevisioDbContext db,
        IEnvioEmail email,
        IConfiguration configuracao,
        TimeProvider relogio,
        ILogger<AlertaVencimentosService> logger,
        IEnvioWhatsApp? whatsapp = null)
    {
        return new AlertaVencimentosService(
            new Repositorio<Cliente>(db),
            new Repositorio<Usuario>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            email,
            configuracao,
            relogio,
            logger,
            Options.Create(new AlertaVencimentosOptions()),
            new Repositorio<FormaPagamento>(db),
            Options.Create(new FormasPagamentoOptions()),
            whatsapp ?? new WhatsAppDeTeste { Configurado = false });
    }

    public static EnvioWhatsAppService EnvioWhatsAppService(PrevisioDbContext db, IEnvioWhatsApp whatsapp, TimeProvider relogio)
    {
        return new EnvioWhatsAppService(
            new Repositorio<EnvioWhatsApp>(db), whatsapp, relogio, NullLogger<EnvioWhatsAppService>.Instance);
    }

    public static AlertaWhatsAppService AlertaWhatsAppService(
        PrevisioDbContext db, IEnvioWhatsApp whatsapp, IConfiguration configuracao, TimeProvider relogio, IEscopoDados? escopo = null)
    {
        return new AlertaWhatsAppService(
            new Repositorio<Cliente>(db),
            new Repositorio<Usuario>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<FormaPagamento>(db),
            EnvioWhatsAppService(db, whatsapp, relogio),
            whatsapp,
            configuracao,
            relogio,
            NullLogger<AlertaWhatsAppService>.Instance,
            Options.Create(new AlertaVencimentosOptions()),
            Options.Create(new FormasPagamentoOptions()),
            escopo: escopo);
    }

    public static MeuWhatsAppService MeuWhatsAppService(PrevisioDbContext db, TimeProvider relogio)
    {
        return new MeuWhatsAppService(new Repositorio<Usuario>(db), relogio);
    }

    public static LancamentoNotaService LancamentoNotaService(
        PrevisioDbContext db,
        IErp bling,
        TokenBlingService tokens,
        ConferenciaBlingService conferencia)
    {
        return new LancamentoNotaService(
            new Repositorio<NotaFiscal>(db),
            new Repositorio<Cliente>(db),
            new Repositorio<FalhaProcessamento>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new CategoriaLancamentoService(
                new Repositorio<RegraCategoria>(db),
                new Repositorio<Cliente>(db),
                new Repositorio<ContaPagarSincronizada>(db),
                new Repositorio<CategoriaFinanceira>(db),
                new CategoriasBlingService(new Repositorio<CategoriaFinanceira>(db), bling, NullLogger<CategoriasBlingService>.Instance),
                Options.Create(new CategoriasOptions())),
            FormaPagamentoLancamento(db, bling),
            bling,
            tokens,
            conferencia,
            NullLogger<LancamentoNotaService>.Instance);
    }

    public static SincronizacaoContasService SincronizacaoContasService(
        PrevisioDbContext db,
        IErp bling,
        TokenBlingService tokens,
        IOptions<SincronizacaoOptions> opcoes)
    {
        return new SincronizacaoContasService(
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<FalhaProcessamento>(db),
            bling,
            tokens,
            opcoes,
            ContasAntigasEmAberto(db, bling, NullLogger<ContasAntigasEmAberto>.Instance),
            FornecedoresBlingService(db, bling, NullLogger<FornecedoresBlingService>.Instance),
            ConferenciaBlingService(db, bling),
            new ContasReceberBlingService(
                new Repositorio<ContaReceberSincronizada>(db),
                bling,
                FornecedoresBlingService(db, bling, NullLogger<FornecedoresBlingService>.Instance),
                NullLogger<ContasReceberBlingService>.Instance),
            new CategoriasBlingService(new Repositorio<CategoriaFinanceira>(db), bling, NullLogger<CategoriasBlingService>.Instance),
            FormasPagamentoBling(db, bling),
            NullLogger<SincronizacaoContasService>.Instance);
    }

    public static FormasPagamentoBlingService FormasPagamentoBling(PrevisioDbContext db, IErp bling)
    {
        return new FormasPagamentoBlingService(
            new Repositorio<FormaPagamento>(db),
            bling,
            Options.Create(new FormasPagamentoOptions()),
            NullLogger<FormasPagamentoBlingService>.Instance);
    }

    public static FormaPagamentoLancamentoService FormaPagamentoLancamento(PrevisioDbContext db, IErp bling)
    {
        return new FormaPagamentoLancamentoService(
            new Repositorio<RegraFormaPagamento>(db),
            new Repositorio<Cliente>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<FormaPagamento>(db),
            FormasPagamentoBling(db, bling),
            Options.Create(new FormasPagamentoOptions()));
    }

    public static FormasPagamentoService FormasPagamentoService(PrevisioDbContext db)
    {
        return new FormasPagamentoService(
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<FormaPagamento>(db),
            new Repositorio<RegraFormaPagamento>(db),
            new Repositorio<NotaFiscal>(db),
            Options.Create(new FormasPagamentoOptions()));
    }

    public static ContasAntigasEmAberto ContasAntigasEmAberto(
        PrevisioDbContext db,
        IErp bling,
        ILogger<ContasAntigasEmAberto> logger)
    {
        return new ContasAntigasEmAberto(
            new Repositorio<ContaPagarSincronizada>(db),
            bling,
            logger);
    }

    public static FornecedoresBlingService FornecedoresBlingService(
        PrevisioDbContext db,
        IErp bling,
        ILogger<FornecedoresBlingService> logger)
    {
        return new FornecedoresBlingService(
            new Repositorio<ParcelaNota>(db),
            new Repositorio<FornecedorErp>(db),
            bling,
            logger);
    }

    public static TokenBlingService TokenBlingService(
        IErp bling,
        PrevisioDbContext db,
        IProtetorSegredos protetor,
        ILogger<TokenBlingService> logger)
    {
        return new TokenBlingService(
            bling,
            new Repositorio<Cliente>(db),
            protetor,
            logger);
    }

    public static SaudeService SaudeService(
        PrevisioDbContext db,
        AvisosService avisos,
        IAgendaJobs agenda,
        TimeProvider relogio,
        Previsio.Aplicacao.LeituraEmail.CaixaPrevisioOptions? caixaPrevisio = null)
    {
        return new SaudeService(
            new Repositorio<Cliente>(db),
            new Repositorio<Aviso>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<EnvioWhatsApp>(db),
            avisos,
            agenda,
            relogio,
            new Repositorio<CaixaPrevisio>(db),
            ConfiguracaoCaixaPrevisio(db, new ProtetorSegredos(new EphemeralDataProtectionProvider()), caixaPrevisio, relogio));
    }

    /// <summary>
    /// Servidor da caixa do Previsio: a tela (tabela caixa_previsio) ou, enquanto ela nunca foi salva,
    /// "servidor" (a seção CaixaPrevisio:* da configuração). Com "conexao", a tela também testa.
    /// </summary>
    public static Previsio.Aplicacao.LeituraEmail.CaixaPrevisioConfiguracaoService ConfiguracaoCaixaPrevisio(
        PrevisioDbContext db,
        IProtetorSegredos protetor,
        Previsio.Aplicacao.LeituraEmail.CaixaPrevisioOptions? servidor = null,
        TimeProvider? relogio = null,
        IConexaoImap? conexao = null)
    {
        Previsio.Aplicacao.Email.TesteEmailService? teste = null;
        if (conexao != null)
        {
            teste = new Previsio.Aplicacao.Email.TesteEmailService(conexao, new Repositorio<Cliente>(db), protetor);
        }
        return new Previsio.Aplicacao.LeituraEmail.CaixaPrevisioConfiguracaoService(
            new Repositorio<CaixaPrevisio>(db),
            new Repositorio<ConfiguracaoSaas>(db),
            protetor,
            Options.Create(servidor ?? new Previsio.Aplicacao.LeituraEmail.CaixaPrevisioOptions()),
            relogio ?? TimeProvider.System,
            teste);
    }

    public static Previsio.Aplicacao.LeituraEmail.LeituraEmailService LeituraEmailService(
        PrevisioDbContext db, ILeitorImap imap, ProtetorSegredos protetor)
    {
        Previsio.Aplicacao.NotasSoPdf.RegistroNotaSoPdf notasSoPdf = RegistroNotaSoPdf(db);
        var ignorados = EmailsIgnoradosService(db, notasSoPdf, TimeProvider.System, Options.Create(new Previsio.Aplicacao.EmailsIgnorados.LeituraEmailOptions()));
        return new Previsio.Aplicacao.LeituraEmail.LeituraEmailService(
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<FalhaProcessamento>(db),
            imap,
            protetor,
            RegistroNotaService(db),
            new Previsio.Core.NFe.LeitorNFe(),
            notasSoPdf,
            ignorados,
            NullLogger<Previsio.Aplicacao.LeituraEmail.LeituraEmailService>.Instance);
    }

    public static NotasSoPdfService NotasSoPdfService(
        PrevisioDbContext db,
        RegistroNotaService registro,
        LeitorNFe leitor,
        IEnvioEmail email,
        TimeProvider relogio,
        ILogger<NotasSoPdfService> logger, IEscopoDados? escopo = null)
    {
        return new NotasSoPdfService(
            new Repositorio<NotaSoPdf>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            registro,
            leitor,
            email,
            relogio,
            logger,
            escopo: escopo);
    }

    public static BuscaXmlSefazService BuscaXmlSefazService(
        PrevisioDbContext db,
        ISefaz sefaz,
        CertificadosService certificados,
        RegistroNotaService registro,
        LeitorNFe leitor,
        TimeProvider relogio,
        ILogger<BuscaXmlSefazService> logger)
    {
        return new BuscaXmlSefazService(
            new Repositorio<Cliente>(db),
            new Repositorio<NotaSoPdf>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<Empresa>(db),
            sefaz,
            certificados,
            registro,
            leitor,
            relogio,
            logger);
    }

    public static Previsio.Aplicacao.Fila.FilaService Fila(PrevisioDbContext db, AvisosService avisos, TimeProvider relogio)
    {
        return new Previsio.Aplicacao.Fila.FilaService(
            new Repositorio<Cliente>(db), new Repositorio<Empresa>(db), new Repositorio<Aviso>(db), new Repositorio<NotaFiscal>(db),
            new Repositorio<ContaPagarSincronizada>(db), new Repositorio<AdiamentoFila>(db), new Repositorio<Usuario>(db), avisos, relogio);
    }

    public static AvisosService AvisosService(
        PrevisioDbContext db,
        IEnvioEmail email,
        IConfiguration configuracao,
        TimeProvider relogio,
        ILogger<AvisosService> logger, IEscopoDados? escopo = null)
    {
        return new AvisosService(
            new Repositorio<Cliente>(db),
            new Repositorio<Aviso>(db),
            new Repositorio<Usuario>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<NotaSoPdf>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<EnvioWhatsApp>(db),
            email,
            configuracao,
            relogio,
            logger,
            escopo: escopo);
    }

    public static ContratosService ContratosService(PrevisioDbContext db, TimeProvider relogio)
    {
        return new ContratosService(
            new Repositorio<Cliente>(db),
            relogio);
    }

    public static AvisosTesteService AvisosTesteService(
        PrevisioDbContext db,
        IEnvioEmail email,
        IConfiguration configuracao,
        TimeProvider relogio,
        ILogger<AvisosTesteService> logger,
        IEscopoDados? escopo = null)
    {
        return new AvisosTesteService(
            new Repositorio<Cliente>(db),
            new Repositorio<Usuario>(db),
            email,
            configuracao,
            relogio,
            logger,
            escopo);
    }

    public static ResumoSemanalService ResumoSemanalService(
        PrevisioDbContext db,
        AvisosService avisos,
        IEnvioEmail email,
        IConfiguration configuracao,
        TimeProvider relogio,
        ILogger<ResumoSemanalService> logger,
        IEnvioWhatsApp? whatsapp = null, IEscopoDados? escopo = null)
    {
        IEnvioWhatsApp provedor = whatsapp ?? new WhatsAppDeTeste { Configurado = false };
        return new ResumoSemanalService(
            new Repositorio<Cliente>(db),
            new Repositorio<Usuario>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<NotaFiscal>(db),
            new Repositorio<Aviso>(db),
            avisos,
            email,
            configuracao,
            relogio,
            logger,
            provedor,
            EnvioWhatsAppService(db, provedor, relogio),
            escopo: escopo);
    }

    public static RegistroNotaService RegistroNotaService(PrevisioDbContext db)
    {
        return new RegistroNotaService(
            new Repositorio<NotaFiscal>(db),
            new Repositorio<Empresa>(db));
    }

    public static RegistroNotaSoPdf RegistroNotaSoPdf(PrevisioDbContext db)
    {
        return new RegistroNotaSoPdf(
            new Repositorio<NotaSoPdf>(db),
            new Repositorio<NotaFiscal>(db));
    }

    public static EmailsIgnoradosService EmailsIgnoradosService(
        PrevisioDbContext db,
        RegistroNotaSoPdf notasSoPdf,
        TimeProvider relogio,
        IOptions<LeituraEmailOptions> opcoes)
    {
        return new EmailsIgnoradosService(
            new Repositorio<EmailIgnorado>(db),
            notasSoPdf,
            relogio,
            opcoes);
    }

    public static Previsio.Aplicacao.Bpo.EscopoClienteFinalService EscopoClienteFinal(PrevisioDbContext db)
    {
        return new Previsio.Aplicacao.Bpo.EscopoClienteFinalService(
            new Repositorio<Cliente>(db),
            new Repositorio<ClienteFinal>(db),
            new Repositorio<Empresa>(db));
    }

    public static Previsio.Aplicacao.Bpo.ClientesFinaisService ClientesFinais(PrevisioDbContext db)
    {
        return new Previsio.Aplicacao.Bpo.ClientesFinaisService(
            new Repositorio<Cliente>(db),
            new Repositorio<ClienteFinal>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<Usuario>(db));
    }

    public static Previsio.Aplicacao.Relatorios.RelatoriosFinanceirosService RelatoriosFinanceiros(PrevisioDbContext db)
    {
        return new Previsio.Aplicacao.Relatorios.RelatoriosFinanceirosService(
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<ContaPagarSincronizada>(db),
            new Repositorio<ContaReceberSincronizada>(db),
            new Repositorio<CategoriaFinanceira>(db));
    }

    public static Previsio.Aplicacao.Cobranca.ResumoCobrancaRede ResumoCobranca(PrevisioDbContext db, Previsio.Aplicacao.Cobranca.CobrancaOptions? opcoes = null)
    {
        return new Previsio.Aplicacao.Cobranca.ResumoCobrancaRede(
            new Repositorio<Plano>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<Usuario>(db),
            new Repositorio<ClienteFinal>(db),
            new OpcoesFixas<Previsio.Aplicacao.Cobranca.CobrancaOptions>(opcoes ?? new Previsio.Aplicacao.Cobranca.CobrancaOptions()));
    }

    public static ClientesService ClientesComCobranca(PrevisioDbContext db, ProtetorSegredos protetor)
    {
        return new ClientesService(new Repositorio<Cliente>(db), new Repositorio<Empresa>(db), protetor, ResumoCobranca(db));
    }

    public static Previsio.Aplicacao.Cobranca.PlanosService Planos(PrevisioDbContext db)
    {
        return new Previsio.Aplicacao.Cobranca.PlanosService(new Repositorio<Plano>(db), new Repositorio<Cliente>(db));
    }

    public static Previsio.Aplicacao.Cobranca.CobrancaService Cobranca(
        PrevisioDbContext db, IGatewayCobranca gateway, TimeProvider relogio, Previsio.Aplicacao.Cobranca.CobrancaOptions? opcoes = null)
    {
        return new Previsio.Aplicacao.Cobranca.CobrancaService(
            new Repositorio<Cliente>(db),
            new Repositorio<Plano>(db),
            new Repositorio<Assinatura>(db),
            new Repositorio<Fatura>(db),
            new Repositorio<EventoGateway>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<Usuario>(db),
            new Repositorio<ClienteFinal>(db),
            gateway,
            new OpcoesFixas<Previsio.Aplicacao.Cobranca.CobrancaOptions>(opcoes ?? new Previsio.Aplicacao.Cobranca.CobrancaOptions()),
            relogio,
            NullLogger<Previsio.Aplicacao.Cobranca.CobrancaService>.Instance);
    }
}
