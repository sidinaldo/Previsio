using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Contratos;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Core.Abstracoes;
using Previsio.Core.Cobranca;
using Previsio.Core.Contratos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Previsio.Tests.Data.Isolamento;
using Xunit;

namespace Previsio.Tests.Aplicacao.Isolamento;

/// <summary>
/// Jobs com o filtro global ligado e sem usuário (como no Hangfire): o ExecutorPorRede processa todas as
/// redes, uma por vez, cada uma vendo só os próprios dados; os jobs reais continuam fazendo o que faziam.
/// </summary>
public class JobsPorRedeTests
{
    private readonly string _banco = BancoComFiltro.NovoNome();
    private readonly DuasRedes _redes = new DuasRedes();
    private readonly List<string> _registro = new List<string>();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    // Quarta, 11/11/2026, 9h em Brasília
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();

    public JobsPorRedeTests()
    {
        EscopoDados sistema = EscopoDados.SemUsuario();
        using PrevisioDbContext db = BancoComFiltro.Criar(sistema, _banco);
        using (sistema.UsarSistema())
        {
            _redes.Gravar(db);
        }
    }

    // A montagem da API (escopo sem usuário, contexto com filtro, repositórios) com os serviços do teste
    private ServiceProvider Servicos(Action<IServiceCollection>? extras = null)
    {
        var servicos = new ServiceCollection();
        servicos.AddLogging();
        servicos.AddScoped<IEscopoDados>(_ => EscopoDados.SemUsuario());
        servicos.AddScoped(provedor => BancoComFiltro.Criar((EscopoDados)provedor.GetRequiredService<IEscopoDados>(), _banco));
        servicos.AddScoped(typeof(IRepositorio<>), typeof(Repositorio<>));
        servicos.AddScoped<ExecutorPorRede>();
        servicos.AddSingleton(_registro);
        servicos.AddScoped<SondaDeRede>();
        if (extras != null)
        {
            extras(servicos);
        }
        return servicos.BuildServiceProvider();
    }

    private PrevisioDbContext Sistema(out IDisposable modoSistema)
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        modoSistema = escopo.UsarSistema();
        return BancoComFiltro.Criar(escopo, _banco);
    }

    [Fact]
    public async Task Processa_todas_as_redes_uma_por_vez_e_cada_uma_ve_so_o_que_e_dela()
    {
        using ServiceProvider provedor = Servicos();
        using IServiceScope job = provedor.CreateScope();

        int redes = await job.ServiceProvider.GetRequiredService<ExecutorPorRede>()
            .ParaCadaRedeAsync<SondaDeRede>("sonda", (s, c) => s.ExecutarAsync(c), CancellationToken.None);

        int a = _redes.RedeA.Id;
        int b = _redes.RedeB.Id;
        Assert.Equal(2, redes);
        Assert.Equal(new List<string>
        {
            "escopo " + a + ": redes " + a + " empresas " + a + " contas " + a,
            "escopo " + b + ": redes " + b + " empresas " + b + " contas " + b
        }, _registro);
        // O escopo do próprio job (sem usuário) continua sem ver nada
        Assert.Empty(job.ServiceProvider.GetRequiredService<PrevisioDbContext>().Clientes.ToList());
    }

    [Fact]
    public async Task Erro_numa_rede_nao_impede_as_outras_e_o_job_termina_com_falha()
    {
        using ServiceProvider provedor = Servicos();
        using IServiceScope job = provedor.CreateScope();
        int a = _redes.RedeA.Id;

        InvalidOperationException erro = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            job.ServiceProvider.GetRequiredService<ExecutorPorRede>().ParaCadaRedeAsync<SondaDeRede>("sonda", (s, c) =>
            {
                s.FalharNaRede = a;
                return s.ExecutarAsync(c);
            }, CancellationToken.None));

        Assert.Contains("rede " + a, erro.Message);
        Assert.Equal(2, _registro.Count);
    }

    [Fact]
    public async Task Rede_criada_depois_tambem_entra_na_proxima_execucao()
    {
        IDisposable modo;
        using (PrevisioDbContext db = Sistema(out modo))
        {
            var nova = new Cliente();
            nova.Nome = "Rede C";
            db.Clientes.Add(nova);
            db.SaveChanges();
        }
        modo.Dispose();
        using ServiceProvider provedor = Servicos();
        using IServiceScope job = provedor.CreateScope();

        int redes = await job.ServiceProvider.GetRequiredService<ExecutorPorRede>()
            .ParaCadaRedeAsync<SondaDeRede>("sonda", (s, c) => s.ExecutarAsync(c), CancellationToken.None);

        Assert.Equal(3, redes);
    }

    [Fact]
    public async Task Job_de_cobranca_bloqueia_as_inadimplentes_das_duas_redes()
    {
        IDisposable modo;
        using (PrevisioDbContext db = Sistema(out modo))
        {
            foreach (Assinatura assinatura in db.Assinaturas.ToList())
            {
                assinatura.Situacao = SituacaoAssinatura.Inadimplente;
                assinatura.InadimplenteDesde = new DateTime(2026, 10, 1);
            }
            db.SaveChanges();
        }
        modo.Dispose();
        using ServiceProvider provedor = Servicos(s => s.AddScoped(p =>
            ServicosDeTeste.Cobranca(p.GetRequiredService<PrevisioDbContext>(), new GatewayCobrancaDeTeste(), _relogio)));
        using IServiceScope job = provedor.CreateScope();

        await job.ServiceProvider.GetRequiredService<ExecutorPorRede>()
            .ParaCadaRedeAsync<CobrancaService>("cobranca", (s, c) => s.ReavaliarAsync(null, c), CancellationToken.None);

        using (PrevisioDbContext db = Sistema(out modo))
        {
            Assert.All(db.Clientes.ToList(), c => Assert.Equal(BloqueioRede.MotivoInadimplente, c.CobrancaBloqueioMotivo));
        }
        modo.Dispose();
    }

    [Fact]
    public async Task Alerta_de_vencimentos_manda_a_cada_rede_so_as_contas_dela()
    {
        IDisposable modo;
        using (PrevisioDbContext db = Sistema(out modo))
        {
            foreach (ContaPagarSincronizada conta in db.ContasPagar.Include(c => c.Empresa).ToList())
            {
                conta.Vencimento = new DateTime(2026, 11, 11);
                conta.Valor = 100;
                conta.Situacao = SituacaoConta.EmAberto;
                conta.FornecedorNome = "FORNECEDOR DA " + conta.Empresa!.Nome.ToUpperInvariant();
            }
            db.SaveChanges();
        }
        modo.Dispose();
        IConfiguration configuracao = new ConfigurationBuilder().Build();
        using ServiceProvider provedor = Servicos(s => s.AddScoped(p => ServicosDeTeste.AlertaVencimentosService(
            p.GetRequiredService<PrevisioDbContext>(), _email, configuracao, _relogio, NullLogger<AlertaVencimentosService>.Instance)));
        using IServiceScope job = provedor.CreateScope();

        await job.ServiceProvider.GetRequiredService<ExecutorPorRede>()
            .ParaCadaRedeAsync<AlertaVencimentosService>("alerta-vencimentos", (s, c) => s.EnviarDevidosAsync(c), CancellationToken.None);

        Assert.Equal(2, _email.Enviados.Count);
        MensagemEmail paraA = _email.Enviados.Single(e => e.Para == "gestor" + _redes.RedeA.Id + "@rede.com");
        MensagemEmail paraB = _email.Enviados.Single(e => e.Para == "gestor" + _redes.RedeB.Id + "@rede.com");
        Assert.Contains("FORNECEDOR DA LOJA REDE A", paraA.Texto);
        Assert.DoesNotContain("REDE B", paraA.Texto);
        Assert.Contains("FORNECEDOR DA LOJA REDE B", paraB.Texto);
        Assert.DoesNotContain("REDE A", paraB.Texto);
    }

    [Fact]
    public async Task Aviso_do_fim_do_teste_chega_ao_admin_e_a_cada_rede_so_o_dela()
    {
        IDisposable modo;
        using (PrevisioDbContext db = Sistema(out modo))
        {
            foreach (Cliente rede in db.Clientes.ToList())
            {
                rede.Contrato = SituacaoContrato.EmTeste;
                rede.TesteTerminaEm = PeriodoTeste.Termino(new DateTime(2026, 11, 11), 2);
            }
            var admin = new Usuario();
            admin.Nome = "Soft.IO";
            admin.Email = "admin@softio.com";
            admin.SenhaHash = "x";
            admin.Perfil = PerfilUsuario.Admin;
            db.Usuarios.Add(admin);
            db.SaveChanges();
        }
        modo.Dispose();
        IConfiguration configuracao = new ConfigurationBuilder().Build();
        using ServiceProvider provedor = Servicos(s => s.AddScoped(p => ServicosDeTeste.AvisosTesteService(
            p.GetRequiredService<PrevisioDbContext>(), _email, configuracao, _relogio, NullLogger<AvisosTesteService>.Instance,
            p.GetRequiredService<IEscopoDados>())));
        using IServiceScope job = provedor.CreateScope();

        await job.ServiceProvider.GetRequiredService<ExecutorPorRede>()
            .ParaCadaRedeAsync<AvisosTesteService>("avisos-teste", (s, c) => s.EnviarAsync(c), CancellationToken.None);

        List<MensagemEmail> doAdmin = _email.Enviados.Where(e => e.Para == "admin@softio.com").ToList();
        Assert.Equal(2, doAdmin.Count);
        Assert.Contains(doAdmin, e => e.Texto.Contains("Rede A"));
        Assert.Contains(doAdmin, e => e.Texto.Contains("Rede B"));
        MensagemEmail paraA = Assert.Single(_email.Enviados, e => e.Para == "gestor" + _redes.RedeA.Id + "@rede.com");
        Assert.Contains("Rede A", paraA.Texto);
        Assert.DoesNotContain("Rede B", paraA.Texto);
    }

    [Fact]
    public async Task Job_de_um_registro_acha_a_rede_dona_e_roda_so_nela()
    {
        using ServiceProvider provedor = Servicos();
        using IServiceScope job = provedor.CreateScope();
        ExecutorPorRede executor = job.ServiceProvider.GetRequiredService<ExecutorPorRede>();
        int notaDaB = _redes.DaRedeB["NotaFiscal"];

        int? rede = await executor.RedeDeAsync(job.ServiceProvider.GetRequiredService<IRepositorio<NotaFiscal>>(),
            n => n.Id == notaDaB, n => n.ClienteId, CancellationToken.None);
        await executor.NaRedeAsync<SondaDeRede>(rede!.Value, (s, c) => s.ExecutarAsync(c), CancellationToken.None);
        int? inexistente = await executor.RedeDeAsync(job.ServiceProvider.GetRequiredService<IRepositorio<NotaFiscal>>(),
            n => n.Id == -1, n => n.ClienteId, CancellationToken.None);

        int b = _redes.RedeB.Id;
        Assert.Equal(b, rede);
        Assert.Null(inexistente);
        Assert.Equal(new List<string> { "escopo " + b + ": redes " + b + " empresas " + b + " contas " + b }, _registro);
    }
}
