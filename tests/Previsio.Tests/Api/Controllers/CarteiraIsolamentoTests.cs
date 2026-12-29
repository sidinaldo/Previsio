using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.Options;
using Previsio.Api.Autenticacao;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Categorias;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Contas;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Exportacao;
using Previsio.Aplicacao.Sincronizacao;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Core.Painel.Modelos;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Api.Controllers;

/// <summary>
/// Carteira por operador: a pessoa da equipe do BPO restrita à carteira (aqui, só Alfa) não vê nada de
/// Beta nem do que está sem cliente final, em nenhuma rota. O banco é o da API: com o filtro global.
/// </summary>
public class CarteiraIsolamentoTests
{
    private readonly string _nome = BancoComFiltro.NovoNome();
    private readonly PrevisioDbContext _tudo;
    private CenarioBpo _c = null!;
    private PrevisioDbContext _db = null!;
    private ClaimsPrincipal _principal = null!;

    public CarteiraIsolamentoTests()
    {
        var sistema = EscopoDados.SemUsuario();
        sistema.UsarSistema();
        _tudo = BancoComFiltro.Criar(sistema, _nome);
    }

    private async Task Cenario(params string[] carteira)
    {
        _c = await CenarioBpo.CriarAsync(_tudo, RelogioBrasil.Hoje());
        var ids = new List<int>();
        if (carteira.Contains("Alfa"))
        {
            ids.Add(_c.Alfa.Id);
        }
        _principal = UsuarioDeTeste.PrincipalDaCarteira(_c.Bpo.Id, _c.UsuarioBpo.Id, ids.ToArray());
        _db = BancoComFiltro.Criar(new EscopoDados(() => _principal), _nome);
    }

    private T Com<T>(T controller) where T : ControllerBase
    {
        controller.ControllerContext = UsuarioDeTeste.Contexto(_principal);
        return controller;
    }

    private PainelController Painel()
    {
        return Com(new PainelController(
            ServicosDeTeste.Painel(_db), new AcessoEmpresaService(new Repositorio<Empresa>(_db)), ServicosDeTeste.EscopoClienteFinal(_db)));
    }

    private RelatoriosController Relatorios()
    {
        return Com(new RelatoriosController(
            ServicosDeTeste.Dossie(_db), ServicosDeTeste.EscopoClienteFinal(_db), ServicosDeTeste.RelatoriosFinanceiros(_db)));
    }

    private ExportacaoController Exportacao()
    {
        ContasPagarService pagar = ServicosDeTeste.ContasPagarService(_db, TimeProvider.System, Options.Create(new SincronizacaoOptions()));
        ContasReceberService receber = ServicosDeTeste.ContasReceberService(_db, TimeProvider.System, Options.Create(new SincronizacaoOptions()));
        var exportacao = new ExportacaoService(ServicosDeTeste.Notas(_db, new FilaDeJobsDeTeste()), pagar, receber, TimeProvider.System);
        return Com(new ExportacaoController(exportacao, ServicosDeTeste.EscopoClienteFinal(_db)));
    }

    private CategoriasController Categorias()
    {
        return Com(new CategoriasController(new CategoriasService(
            new Repositorio<Cliente>(_db), new Repositorio<Empresa>(_db), new Repositorio<CategoriaFinanceira>(_db),
            new Repositorio<RegraCategoria>(_db), new Repositorio<NotaFiscal>(_db), Options.Create(new CategoriasOptions()))));
    }

    private static void SoAlfa(string texto)
    {
        foreach (string proibido in new[] { "Beta", "BETA", "22222222", "Escritório BPO", "33333333", "FORNECEDOR BPO", "Sem cliente final" })
        {
            Assert.DoesNotContain(proibido, texto);
        }
        foreach (decimal valor in new[]
        {
            CenarioBpo.ValorB1, CenarioBpo.ValorB2, CenarioBpo.VencidaB, CenarioBpo.ValorSemVinculo, 7777.77m, 9999.99m, 8888.88m
        })
        {
            Assert.DoesNotContain(valor.ToString(CultureInfo.InvariantCulture), texto);
        }
    }

    private static string Json(object? valor)
    {
        return JsonSerializer.Serialize(valor, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    private static string TextoDoXlsx(byte[] arquivo)
    {
        var texto = new StringBuilder();
        using (var zip = new ZipArchive(new MemoryStream(arquivo)))
        {
            foreach (ZipArchiveEntry entrada in zip.Entries)
            {
                using (var leitor = new StreamReader(entrada.Open()))
                {
                    texto.Append(leitor.ReadToEnd());
                }
            }
        }
        return texto.ToString();
    }

    [Fact]
    public async Task Painel_mostra_so_a_carteira_e_o_link_direto_de_outro_cliente_nao_abre()
    {
        await Cenario("Alfa");

        ResumoPainel todos = (await Painel().Resumo(_c.Bpo.Id, 30, null, CancellationToken.None)).Value!;
        ActionResult<ResumoPainel> alfa = await Painel().Resumo(_c.Bpo.Id, 30, _c.Alfa.Id, CancellationToken.None);
        ActionResult<ResumoPainel> beta = await Painel().Resumo(_c.Bpo.Id, 30, _c.Beta.Id, CancellationToken.None);
        ActionResult<ResumoPainel> semClienteFinal = await Painel().Resumo(_c.Bpo.Id, 30, 0, CancellationToken.None);
        ActionResult<List<VencimentoDiaDto>> deB = await Painel().Vencimentos(_c.B1.Id, 30, CancellationToken.None);
        ActionResult<List<VencimentoDiaDto>> semVinculo = await Painel().Vencimentos(_c.SemVinculo.Id, 30, CancellationToken.None);
        ActionResult<List<VencimentoDiaDto>> deA = await Painel().Vencimentos(_c.A1.Id, 30, CancellationToken.None);

        Assert.Equal(new[] { "Auto Peças Alfa" }, todos.ClientesFinais.Select(f => f.Nome).ToArray());
        SoAlfa(Json(todos));
        Assert.Equal(CenarioBpo.ValorA1 + CenarioBpo.ValorA2, alfa.Value!.TotalPeriodo);
        Assert.IsType<NotFoundObjectResult>(beta.Result);
        Assert.IsType<ForbidResult>(semClienteFinal.Result);
        Assert.IsType<NotFoundObjectResult>(deB.Result);
        Assert.IsType<NotFoundObjectResult>(semVinculo.Result);
        Assert.Equal(CenarioBpo.ValorA1, deA.Value!.Sum(d => d.Valor));
    }

    [Fact]
    public async Task Relatorios_mostram_so_a_carteira()
    {
        await Cenario("Alfa");
        DateTime hoje = RelogioBrasil.Hoje();

        var deBeta = await Relatorios().Obter(_c.Bpo.Id, null, hoje.AddDays(-30), hoje.AddDays(30), _c.Beta.Id, CancellationToken.None);
        var deTodos = await Relatorios().Obter(_c.Bpo.Id, null, hoje.AddDays(-30), hoje.AddDays(30), null, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(deBeta.Result);
        SoAlfa(Json(deTodos.Value));
    }

    [Fact]
    public async Task Planilhas_mostram_so_a_carteira()
    {
        await Cenario("Alfa");
        ExportacaoController controller = Exportacao();

        var arquivos = new List<IActionResult>
        {
            await controller.ContasPagar(_c.Bpo.Id, null, null, null, null, null, null, null, null, null, null, null, CancellationToken.None),
            await controller.ContasReceber(_c.Bpo.Id, null, null, null, null, null, null, null, CancellationToken.None),
            await controller.Notas(_c.Bpo.Id, null, null, null, null, null, null, null, CancellationToken.None)
        };

        foreach (IActionResult arquivo in arquivos)
        {
            string texto = TextoDoXlsx(Assert.IsType<FileContentResult>(arquivo).FileContents);
            Assert.Contains("Alfa Matriz", texto);
            SoAlfa(texto);
        }
    }

    [Fact]
    public async Task Clientes_finais_empresas_e_notas_de_fora_nao_existem_para_ele()
    {
        await Cenario("Alfa");

        List<ClienteFinalDto> lista = (await ServicosDeTeste.ClientesFinais(_db).ListarAsync(_c.Bpo.Id, CancellationToken.None)).Valor!;

        Assert.Equal(new[] { "Auto Peças Alfa" }, lista.Select(f => f.Nome).ToArray());
        Assert.Equal(new[] { "Alfa Filial", "Alfa Matriz" }, _db.Empresas.Select(e => e.Nome).OrderBy(n => n).ToArray());
        Assert.Equal(new[] { "1001" }, _db.NotasFiscais.Select(n => n.Numero).ToArray());
        Assert.Equal(2, _db.ContasPagar.Count());
        Assert.Equal(1, _db.ContasReceber.Count());
    }

    [Fact]
    public async Task Avisos_falhas_pdfs_e_regras_de_fora_ficam_escondidos()
    {
        await Cenario("Alfa");
        foreach (Empresa? empresa in new[] { _c.A1, _c.B1, _c.SemVinculo, null })
        {
            string nome = empresa?.Nome ?? "geral";
            _tudo.Avisos.Add(new Aviso { ClienteId = _c.Bpo.Id, EmpresaId = empresa?.Id, Tipo = TipoAviso.NotaComProblema, Chave = nome, Titulo = nome });
            _tudo.Falhas.Add(new FalhaProcessamento { ClienteId = _c.Bpo.Id, EmpresaId = empresa?.Id, Mensagem = nome });
            _tudo.NotasSoPdf.Add(new NotaSoPdf { ClienteId = _c.Bpo.Id, EmpresaCaixaId = _c.A1.Id, EmpresaDestinoId = empresa?.Id, Motivo = nome });
        }
        _tudo.EmailsIgnorados.Add(new EmailIgnorado { ClienteId = _c.Bpo.Id });
        foreach (int? clienteFinal in new int?[] { null, _c.Alfa.Id, _c.Beta.Id })
        {
            _tudo.RegrasCategoria.Add(new RegraCategoria { ClienteId = _c.Bpo.Id, ClienteFinalId = clienteFinal, CnpjFornecedor = "1" });
        }
        await _tudo.SaveChangesAsync();

        Assert.Equal(new[] { "Alfa Matriz" }, _db.Avisos.Select(a => a.Titulo).ToArray());
        Assert.Equal(new[] { "Alfa Matriz" }, _db.Falhas.Select(f => f.Mensagem).ToArray());
        // Sem destino identificado, vale a caixa que recebeu o e-mail
        Assert.Equal(new[] { "Alfa Matriz", "geral" }, _db.NotasSoPdf.Select(n => n.Motivo).OrderBy(m => m).ToArray());
        Assert.Empty(_db.EmailsIgnorados);
        Assert.Equal(new int?[] { null, _c.Alfa.Id }, _db.RegrasCategoria.Select(r => r.ClienteFinalId).OrderBy(id => id).ToArray());
    }

    [Fact]
    public async Task Carteira_vazia_nao_mostra_nada()
    {
        await Cenario();

        Assert.Empty(_db.ClientesFinais);
        Assert.Empty(_db.Empresas);
        Assert.Empty(_db.ContasPagar);
        Assert.Empty(_db.NotasFiscais);
    }

    [Fact]
    public async Task Regras_da_carteira_pode_mudar_e_as_gerais_e_de_outros_nao()
    {
        await Cenario("Alfa");
        _tudo.Categorias.Add(new CategoriaFinanceira { EmpresaId = _c.A1.Id, ErpId = 1, Descricao = "Fretes", Tipo = 1 });
        var geral = new RegraCategoria { ClienteId = _c.Bpo.Id, CnpjFornecedor = "12345678000199", Categoria = "Fretes" };
        _tudo.RegrasCategoria.Add(geral);
        await _tudo.SaveChangesAsync();
        var padrao = new CategoriaPadraoDto { Categoria = "Fretes" };
        var regra = new NovaRegraCategoriaDto { CnpjFornecedor = "12345678000199", Categoria = "Fretes" };
        CategoriasController controller = Categorias();

        Assert.IsType<ForbidResult>((await controller.Obter(_c.Bpo.Id, null, CancellationToken.None)).Result);
        Assert.IsType<ForbidResult>((await controller.AlterarPadrao(_c.Bpo.Id, null, padrao, CancellationToken.None)).Result);
        Assert.IsType<ForbidResult>((await controller.SalvarRegra(_c.Bpo.Id, null, regra, CancellationToken.None)).Result);
        Assert.IsType<NotFoundObjectResult>((await controller.AlterarPadrao(_c.Bpo.Id, _c.Beta.Id, padrao, CancellationToken.None)).Result);
        Assert.IsType<NotFoundObjectResult>((await controller.SalvarRegra(_c.Bpo.Id, _c.Beta.Id, regra, CancellationToken.None)).Result);
        Assert.IsType<NotFoundObjectResult>((await controller.RemoverRegra(_c.Bpo.Id, geral.Id, CancellationToken.None)).Result);
        ActionResult<ConfiguracaoCategoriasDto> daCarteira = await controller.SalvarRegra(_c.Bpo.Id, _c.Alfa.Id, regra, CancellationToken.None);
        Assert.Null(daCarteira.Result);
        Assert.Single(daCarteira.Value!.Regras);
    }

    [Fact]
    public void Configuracoes_da_rede_e_cnpj_novo_sao_de_quem_ve_todos()
    {
        var bloqueadas = new List<string>();
        foreach (Type controller in typeof(BloqueioCarteiraFiltro).Assembly.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract))
        {
            foreach (MethodInfo metodo in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (metodo.GetCustomAttributes(typeof(HttpMethodAttribute), true).Length == 0)
                {
                    continue;
                }
                var descritor = new ControllerActionDescriptor { MethodInfo = metodo, ControllerTypeInfo = controller.GetTypeInfo() };
                if (BloqueioCarteiraFiltro.SoQuemVeTodos(descritor))
                {
                    bloqueadas.Add(controller.Name.Replace("Controller", ""));
                }
            }
        }

        Assert.Equal(new[] { "AlertasVencimento", "Clientes", "ConferenciaBling", "ContasReceber", "ResumoSemanal" }, bloqueadas.OrderBy(n => n).ToArray());
    }

    [Fact]
    public async Task Atualizar_os_avisos_pela_carteira_nao_fecha_nem_repete_os_dos_outros()
    {
        await Cenario("Alfa");
        var relogio = new RelogioDeTeste { Agora = DateTimeOffset.UtcNow };
        var configuracao = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<Previsio.Aplicacao.Avisos.AvisosService>.Instance;
        await ServicosDeTeste.AvisosService(_tudo, new EnvioEmailDeTeste(), configuracao, relogio, logger).AtualizarAsync(_c.Bpo.Id, CancellationToken.None);
        List<string> antes = _tudo.Avisos.Where(a => a.ResolvidoEm == null).Select(a => a.Chave).OrderBy(c => c).ToList();

        var escopo = new EscopoDados(() => _principal);
        PrevisioDbContext db = BancoComFiltro.Criar(escopo, _nome);
        await ServicosDeTeste.AvisosService(db, new EnvioEmailDeTeste(), configuracao, relogio, logger, escopo).AtualizarAsync(_c.Bpo.Id, CancellationToken.None);

        _tudo.ChangeTracker.Clear();
        List<string> depois = _tudo.Avisos.Where(a => a.ResolvidoEm == null).Select(a => a.Chave).OrderBy(c => c).ToList();
        Assert.NotEmpty(antes);
        Assert.Equal(antes, depois);
    }
}
