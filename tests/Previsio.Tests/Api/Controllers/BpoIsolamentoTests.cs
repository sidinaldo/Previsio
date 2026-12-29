using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Previsio.Api.Controllers;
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
/// Modo BPO: o usuário de um cliente final só enxerga as empresas dele, em todas as rotas de consulta
/// (painel, dossiê, contas, notas, exportações e empresas); outro cliente final do mesmo BPO responde 403.
/// O BPO vê cada cliente final separado, e a rede comum continua igual.
/// </summary>
public class BpoIsolamentoTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private CenarioBpo _c = null!;

    private async Task Cenario()
    {
        _c = await CenarioBpo.CriarAsync(_db, RelogioBrasil.Hoje());
    }

    private PainelController Painel(ControllerContext usuario)
    {
        var controller = new PainelController(
            ServicosDeTeste.Painel(_db), new AcessoEmpresaService(new Repositorio<Empresa>(_db)), ServicosDeTeste.EscopoClienteFinal(_db));
        controller.ControllerContext = usuario;
        return controller;
    }

    private RelatoriosController Relatorios(ControllerContext usuario)
    {
        var controller = new RelatoriosController(ServicosDeTeste.Dossie(_db), ServicosDeTeste.EscopoClienteFinal(_db), ServicosDeTeste.RelatoriosFinanceiros(_db));
        controller.ControllerContext = usuario;
        return controller;
    }

    private ContasPagarService ContasPagar()
    {
        return ServicosDeTeste.ContasPagarService(_db, TimeProvider.System, Options.Create(new SincronizacaoOptions()));
    }

    private ContasReceberService ContasReceber()
    {
        return ServicosDeTeste.ContasReceberService(_db, TimeProvider.System, Options.Create(new SincronizacaoOptions()));
    }

    private ExportacaoController Exportacao(ControllerContext usuario)
    {
        var exportacao = new ExportacaoService(ServicosDeTeste.Notas(_db, new FilaDeJobsDeTeste()), ContasPagar(), ContasReceber(), TimeProvider.System);
        var controller = new ExportacaoController(exportacao, ServicosDeTeste.EscopoClienteFinal(_db));
        controller.ControllerContext = usuario;
        return controller;
    }

    private ControllerContext Alfa()
    {
        return UsuarioDeTeste.DoClienteFinal(_c.Bpo.Id, _c.Alfa.Id, _c.UsuarioAlfa.Id);
    }

    private static string Json(object valor)
    {
        return JsonSerializer.Serialize(valor);
    }

    private static string Numero(decimal valor)
    {
        return valor.ToString(CultureInfo.InvariantCulture);
    }

    private static void SemNadaDeBeta(string texto)
    {
        Assert.DoesNotContain("Beta", texto);
        Assert.DoesNotContain("BETA", texto);
        Assert.DoesNotContain("22222222", texto);
        foreach (decimal valor in new[] { CenarioBpo.ValorB1, CenarioBpo.ValorB2, CenarioBpo.VencidaB, 7777.77m, 9999.99m, 8888.88m })
        {
            Assert.DoesNotContain(Numero(valor), texto);
        }
        Assert.DoesNotContain(Numero(CenarioBpo.ValorSemVinculo), texto);
        Assert.DoesNotContain("Escritório BPO", texto);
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
    public async Task Painel_do_cliente_final_A_mostra_so_os_2_cnpjs_de_A()
    {
        await Cenario();

        ActionResult<ResumoPainel> resposta = await Painel(Alfa()).Resumo(_c.Bpo.Id, 30, null, CancellationToken.None);

        ResumoPainel painel = resposta.Value!;
        Assert.False(painel.PorClienteFinal);
        Assert.Equal(_c.Alfa.Id, painel.ClienteFinalId);
        Assert.Equal("Auto Peças Alfa", painel.ClienteFinalNome);
        Assert.Equal(new[] { "Alfa Filial", "Alfa Matriz" }, painel.Empresas.Select(e => e.Nome).OrderBy(n => n).ToArray());
        Assert.Equal(CenarioBpo.ValorA1 + CenarioBpo.ValorA2, painel.TotalPeriodo);
        Assert.Equal(0, painel.QuantidadeVencidas);
        Assert.Equal(1, painel.NotasPendentes);
        SemNadaDeBeta(Json(painel));
    }

    [Fact]
    public async Task Usuario_de_A_pedindo_o_painel_de_B_recebe_403()
    {
        await Cenario();

        ActionResult<ResumoPainel> resposta = await Painel(Alfa()).Resumo(_c.Bpo.Id, 30, _c.Beta.Id, CancellationToken.None);

        Assert.IsType<ForbidResult>(resposta.Result);
    }

    [Fact]
    public async Task Usuario_de_A_nao_entra_em_outra_rede()
    {
        await Cenario();

        ActionResult<ResumoPainel> resposta = await Painel(Alfa()).Resumo(_c.RedeComum.Id, 30, null, CancellationToken.None);

        Assert.IsType<ForbidResult>(resposta.Result);
    }

    [Fact]
    public async Task Vencimentos_da_empresa_de_B_pelo_usuario_de_A_recebe_403_e_a_propria_responde()
    {
        await Cenario();

        ActionResult<List<VencimentoDiaDto>> deB = await Painel(Alfa()).Vencimentos(_c.B1.Id, 30, CancellationToken.None);
        ActionResult<List<VencimentoDiaDto>> deA = await Painel(Alfa()).Vencimentos(_c.A1.Id, 30, CancellationToken.None);
        ActionResult<List<VencimentoDiaDto>> deOutraRede = await Painel(Alfa()).Vencimentos(_c.Loja1.Id, 30, CancellationToken.None);

        Assert.IsType<ForbidResult>(deB.Result);
        Assert.NotNull(deA.Value);
        Assert.Equal(CenarioBpo.ValorA1, deA.Value!.Sum(d => d.Valor));
        Assert.IsType<NotFoundObjectResult>(deOutraRede.Result);
    }

    [Fact]
    public async Task Painel_do_bpo_sem_filtro_traz_um_total_por_cliente_final_sem_misturar()
    {
        await Cenario();

        ActionResult<ResumoPainel> resposta = await Painel(UsuarioDeTeste.Gestor(_c.Bpo.Id, _c.GestorBpo.Id))
            .Resumo(_c.Bpo.Id, 30, null, CancellationToken.None);

        ResumoPainel painel = resposta.Value!;
        Assert.True(painel.PorClienteFinal);
        Assert.Equal(0, painel.TotalPeriodo);
        Assert.Empty(painel.Empresas);
        Assert.Equal(new[] { "Auto Peças Alfa", "Mercado Beta", "Sem cliente final" }, painel.ClientesFinais.Select(c => c.Nome).ToArray());
        TotalClienteFinal alfa = painel.ClientesFinais[0];
        TotalClienteFinal beta = painel.ClientesFinais[1];
        TotalClienteFinal semVinculo = painel.ClientesFinais[2];
        Assert.Equal(2, alfa.QuantidadeEmpresas);
        Assert.Equal(CenarioBpo.ValorA1 + CenarioBpo.ValorA2, alfa.TotalPeriodo);
        Assert.Equal(2, beta.QuantidadeEmpresas);
        Assert.Equal(CenarioBpo.ValorB1 + CenarioBpo.ValorB2, beta.TotalPeriodo);
        Assert.Equal(1, beta.QuantidadeVencidas);
        Assert.Equal(CenarioBpo.VencidaB, beta.TotalVencidas);
        Assert.Equal(0, semVinculo.ClienteFinalId);
        Assert.Equal(CenarioBpo.ValorSemVinculo, semVinculo.TotalPeriodo);
    }

    [Fact]
    public async Task Bpo_filtra_o_painel_por_cliente_final_e_nao_por_cliente_final_de_outro_bpo()
    {
        await Cenario();
        var outroBpo = new Cliente { Nome = "Outro BPO", EhBpo = true };
        _db.Clientes.Add(outroBpo);
        await _db.SaveChangesAsync();
        var deOutro = new ClienteFinal { ClienteId = outroBpo.Id, Nome = "Cliente do outro" };
        _db.ClientesFinais.Add(deOutro);
        await _db.SaveChangesAsync();
        PainelController controller = Painel(UsuarioDeTeste.DoCliente(_c.Bpo.Id));

        ActionResult<ResumoPainel> beta = await controller.Resumo(_c.Bpo.Id, 30, _c.Beta.Id, CancellationToken.None);
        ActionResult<ResumoPainel> semVinculo = await controller.Resumo(_c.Bpo.Id, 30, 0, CancellationToken.None);
        ActionResult<ResumoPainel> alheio = await controller.Resumo(_c.Bpo.Id, 30, deOutro.Id, CancellationToken.None);

        Assert.Equal(CenarioBpo.ValorB1 + CenarioBpo.ValorB2, beta.Value!.TotalPeriodo);
        Assert.Equal(new[] { "Escritório BPO" }, semVinculo.Value!.Empresas.Select(e => e.Nome).ToArray());
        Assert.IsType<NotFoundObjectResult>(alheio.Result);
    }

    [Fact]
    public async Task Rede_comum_tem_o_painel_de_sempre_e_nao_aceita_filtro_de_cliente_final()
    {
        await Cenario();
        PainelController controller = Painel(UsuarioDeTeste.DoCliente(_c.RedeComum.Id));

        ActionResult<ResumoPainel> painel = await controller.Resumo(_c.RedeComum.Id, 30, null, CancellationToken.None);
        ActionResult<ResumoPainel> comFiltro = await controller.Resumo(_c.RedeComum.Id, 30, _c.Alfa.Id, CancellationToken.None);

        Assert.False(painel.Value!.PorClienteFinal);
        Assert.Empty(painel.Value.ClientesFinais);
        Assert.Null(painel.Value.ClienteFinalId);
        Assert.Equal(2, painel.Value.Empresas.Count);
        Assert.Equal(CenarioBpo.ValorRedeComum * 2, painel.Value.TotalPeriodo);
        Assert.IsType<NotFoundObjectResult>(comFiltro.Result);
    }

    [Fact]
    public async Task Dossie_de_A_nao_contem_nenhum_valor_de_B()
    {
        await Cenario();
        DateTime hoje = RelogioBrasil.Hoje();

        ActionResult<DossieDto> resposta = await Relatorios(Alfa())
            .Obter(_c.Bpo.Id, 30, hoje.AddDays(-10), hoje.AddDays(30), null, CancellationToken.None);

        DossieDto dossie = resposta.Value!;
        Assert.Equal("Auto Peças Alfa", dossie.ClienteFinalNome);
        Assert.Equal(new[] { "Alfa Filial", "Alfa Matriz" }, dossie.Empresas.Select(e => e.Nome).OrderBy(n => n).ToArray());
        Assert.NotNull(dossie.Projecao);
        Assert.NotNull(dossie.Auditoria);
        Assert.NotNull(dossie.Comparativo);
        string json = Json(dossie);
        Assert.Contains(Numero(CenarioBpo.ValorA1 + CenarioBpo.ValorA2), json);
        SemNadaDeBeta(json);
    }

    [Fact]
    public async Task Bpo_gera_o_dossie_so_de_B_e_a_planilha_tambem_fica_so_em_B()
    {
        await Cenario();
        DateTime hoje = RelogioBrasil.Hoje();
        RelatoriosController controller = Relatorios(UsuarioDeTeste.Gestor(_c.Bpo.Id, _c.GestorBpo.Id));

        ActionResult<DossieDto> dossie = await controller.Obter(_c.Bpo.Id, 30, hoje.AddDays(-10), hoje.AddDays(30), _c.Beta.Id, CancellationToken.None);
        IActionResult planilhaDeA = await Relatorios(Alfa()).Exportar(_c.Bpo.Id, 30, hoje.AddDays(-10), hoje.AddDays(30), null, CancellationToken.None);

        string json = Json(dossie.Value!);
        Assert.DoesNotContain("Alfa", json);
        Assert.Contains("Beta Centro", json);
        string planilha = TextoDoXlsx(((FileContentResult)planilhaDeA).FileContents);
        Assert.Contains("Alfa Matriz", planilha);
        SemNadaDeBeta(planilha);
    }

    [Fact]
    public async Task Dossie_de_B_pedido_pelo_usuario_de_A_recebe_403()
    {
        await Cenario();

        ActionResult<DossieDto> resposta = await Relatorios(Alfa()).Obter(_c.Bpo.Id, 30, null, null, _c.Beta.Id, CancellationToken.None);
        IActionResult planilha = await Relatorios(Alfa()).Exportar(_c.Bpo.Id, 30, null, null, _c.Beta.Id, CancellationToken.None);

        Assert.IsType<ForbidResult>(resposta.Result);
        Assert.IsType<ForbidResult>(planilha);
    }

    [Fact]
    public async Task Contas_a_pagar_e_a_receber_do_usuario_de_A_so_trazem_A()
    {
        await Cenario();
        var pagar = new ContasPagarController(ContasPagar(), ServicosDeTeste.EscopoClienteFinal(_db));
        pagar.ControllerContext = Alfa();
        var receber = new ContasReceberController(ContasReceber(), null!, ServicosDeTeste.EscopoClienteFinal(_db));
        receber.ControllerContext = Alfa();

        ActionResult<PaginaContasPagarDto> contas = await pagar.Listar(
            _c.Bpo.Id, null, null, null, "Todas", null, null, null, null, null, 1, 100, null, CancellationToken.None);
        ActionResult<PaginaContasPagarDto> deB = await pagar.Listar(
            _c.Bpo.Id, null, null, null, "Todas", null, null, null, null, null, 1, 100, _c.Beta.Id, CancellationToken.None);
        ActionResult<PaginaContasReceberDto> aReceber = await receber.Listar(
            _c.Bpo.Id, null, null, null, "Todas", null, null, 1, 100, null, CancellationToken.None);

        Assert.Equal(new[] { CenarioBpo.ValorA1, CenarioBpo.ValorA2 }, contas.Value!.Itens.Select(c => c.Valor).OrderBy(v => v).ToArray());
        Assert.IsType<ForbidResult>(deB.Result);
        Assert.Equal(new[] { 11.11m }, aReceber.Value!.Itens.Select(c => c.Valor).ToArray());
    }

    [Fact]
    public async Task Contas_de_empresa_de_B_filtrada_pelo_usuario_de_A_vem_vazia()
    {
        await Cenario();
        var pagar = new ContasPagarController(ContasPagar(), ServicosDeTeste.EscopoClienteFinal(_db));
        pagar.ControllerContext = Alfa();

        ActionResult<PaginaContasPagarDto> contas = await pagar.Listar(
            _c.Bpo.Id, _c.B1.Id, null, null, "Todas", null, null, null, null, null, 1, 100, null, CancellationToken.None);

        Assert.Empty(contas.Value!.Itens);
        Assert.Equal(0, contas.Value.ValorTotal);
    }

    [Fact]
    public async Task Notas_do_usuario_de_A_so_trazem_A()
    {
        await Cenario();
        var notas = new NotasController(ServicosDeTeste.Notas(_db, new FilaDeJobsDeTeste()), ServicosDeTeste.EscopoClienteFinal(_db));
        notas.ControllerContext = Alfa();

        ActionResult<PaginaNotasDto> lista = await notas.Listar(_c.Bpo.Id, null, null, null, null, null, null, 1, 100, null, CancellationToken.None);
        ActionResult<List<NotaDto>> pendentes = await notas.NotasPendentes(_c.Bpo.Id, null, null, CancellationToken.None);
        ActionResult<int> total = await notas.TotalPendentes(_c.Bpo.Id, null, CancellationToken.None);
        ActionResult<PaginaNotasDto> deB = await notas.Listar(_c.Bpo.Id, null, null, null, null, null, null, 1, 100, _c.Beta.Id, CancellationToken.None);

        Assert.Equal(new[] { "1001" }, lista.Value!.Itens.Select(n => n.Numero).ToArray());
        Assert.Equal(new[] { "1001" }, pendentes.Value!.Select(n => n.Numero).ToArray());
        Assert.Equal(1, total.Value);
        Assert.IsType<ForbidResult>(deB.Result);
    }

    [Fact]
    public async Task Exportacoes_do_usuario_de_A_nao_tem_nada_de_B()
    {
        await Cenario();
        ExportacaoController controller = Exportacao(Alfa());

        IActionResult notas = await controller.Notas(_c.Bpo.Id, null, null, null, null, null, null, null, CancellationToken.None);
        IActionResult contas = await controller.ContasPagar(_c.Bpo.Id, 30, null, null, null, null, null, null, null, null, null, null, CancellationToken.None);
        IActionResult receber = await controller.ContasReceber(_c.Bpo.Id, null, null, null, "Todas", null, null, null, CancellationToken.None);
        IActionResult deB = await controller.Notas(_c.Bpo.Id, null, null, null, null, null, null, _c.Beta.Id, CancellationToken.None);

        string textoNotas = TextoDoXlsx(((FileContentResult)notas).FileContents);
        string textoContas = TextoDoXlsx(((FileContentResult)contas).FileContents);
        string textoReceber = TextoDoXlsx(((FileContentResult)receber).FileContents);
        Assert.Contains("1001", textoNotas);
        Assert.Contains("Alfa Matriz", textoContas);
        Assert.Contains("Alfa Matriz", textoReceber);
        SemNadaDeBeta(textoNotas);
        SemNadaDeBeta(textoContas);
        SemNadaDeBeta(textoReceber);
        Assert.IsType<ForbidResult>(deB);
    }

    [Fact]
    public async Task Empresas_do_usuario_de_A_sao_so_as_2_de_A_sem_a_configuracao_do_bpo()
    {
        await Cenario();
        SemVinculoComCaixa();
        await _db.SaveChangesAsync();
        var controller = new ClientesController(
            ServicosDeTeste.Clientes(_db, null!), ServicosDeTeste.Empresas(_db, null!), ServicosDeTeste.ContratosService(_db, TimeProvider.System),
            ServicosDeTeste.ClientesFinais(_db), ServicosDeTeste.EscopoClienteFinal(_db));
        controller.ControllerContext = Alfa();

        ActionResult<List<EmpresaDto>> empresas = await controller.ListarEmpresas(_c.Bpo.Id, null, CancellationToken.None);
        ActionResult<List<EmpresaDto>> deB = await controller.ListarEmpresas(_c.Bpo.Id, _c.Beta.Id, CancellationToken.None);

        Assert.Equal(new[] { "Alfa Filial", "Alfa Matriz" }, empresas.Value!.Select(e => e.Nome).ToArray());
        Assert.All(empresas.Value!, e => Assert.Equal("", e.ImapUsuario));
        Assert.All(empresas.Value!, e => Assert.Equal(_c.Alfa.Id, e.ClienteFinalId));
        Assert.IsType<ForbidResult>(deB.Result);
    }

    [Fact]
    public async Task Limite_e_plano_do_bpo_aparecem_para_a_equipe_e_nao_para_o_cliente_final()
    {
        await Cenario();
        _c.Bpo.Plano = new Plano { Nome = "BPO Start", LimiteCnpjs = 1, Ativo = true };
        await _db.SaveChangesAsync();
        var controller = new ClientesController(
            ServicosDeTeste.ClientesComCobranca(_db, null!), ServicosDeTeste.Empresas(_db, null!), ServicosDeTeste.ContratosService(_db, TimeProvider.System),
            ServicosDeTeste.ClientesFinais(_db), ServicosDeTeste.EscopoClienteFinal(_db));

        controller.ControllerContext = UsuarioDeTeste.Contexto(UsuarioDeTeste.Principal(_c.UsuarioBpo.Id, "Cliente", _c.Bpo.Id));
        ClienteDto equipe = Dto(await controller.Obter(_c.Bpo.Id, CancellationToken.None));
        controller.ControllerContext = Alfa();
        ClienteDto alfa = Dto(await controller.Obter(_c.Bpo.Id, CancellationToken.None));

        Assert.Contains("BPO Start", equipe.AvisoLimite);
        Assert.Equal("BPO Start", equipe.PlanoNome);
        Assert.Null(alfa.AvisoLimite);
        Assert.Null(alfa.PlanoNome);
        Assert.Null(alfa.PlanoId);
    }

    private static ClienteDto Dto(ActionResult<ClienteDto> resposta)
    {
        return resposta.Value ?? (ClienteDto)((ObjectResult)resposta.Result!).Value!;
    }

    private void SemVinculoComCaixa()
    {
        _c.A1.ImapHost = "imap.bpo.com";
        _c.A1.ImapUsuario = "notas-alfa@bpo.com";
    }
}
