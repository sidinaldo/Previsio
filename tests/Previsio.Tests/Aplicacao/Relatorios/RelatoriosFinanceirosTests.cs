using System.IO.Compression;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Exportacao;
using Previsio.Aplicacao.Relatorios;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Relatorios;

/// <summary>
/// DRE simples e realizado × previsto, pelo regime de vencimento: contas pagas, parcialmente pagas,
/// em aberto, devolvidas e canceladas; categorias com o mesmo nome em empresas diferentes; contas de
/// outro mês e de outra rede; rede com o fluxo de caixa desligado; isolamento por rede e cliente final.
/// </summary>
public class RelatoriosFinanceirosTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private static readonly DateTime Outubro = new DateTime(2026, 10, 1);
    private static readonly DateTime FimDeOutubro = new DateTime(2026, 10, 31);

    private Cliente _rede = null!;
    private Cliente _outraRede = null!;
    private Empresa _matriz = null!;
    private Empresa _filial = null!;
    private Empresa _deOutraRede = null!;
    private long _erp = 1;

    private RelatoriosFinanceirosService Servico()
    {
        return ServicosDeTeste.RelatoriosFinanceiros(_db);
    }

    private async Task Cenario(bool fluxoDeCaixa = true)
    {
        _rede = new Cliente { Nome = "Rede Autopeças", MostrarFluxoCaixa = fluxoDeCaixa };
        _outraRede = new Cliente { Nome = "Outra Rede" };
        _db.Clientes.AddRange(_rede, _outraRede);
        await _db.SaveChangesAsync();
        _matriz = new Empresa { ClienteId = _rede.Id, Nome = "Matriz", Cnpj = "11222333000181" };
        _filial = new Empresa { ClienteId = _rede.Id, Nome = "Filial", Cnpj = "11444777000161" };
        _deOutraRede = new Empresa { ClienteId = _outraRede.Id, Nome = "Loja Alheia", Cnpj = "45987123000104" };
        _db.Empresas.AddRange(_matriz, _filial, _deOutraRede);
        await _db.SaveChangesAsync();

        // Mesmo nome de categoria em empresas diferentes soma junto (como no Dossiê)
        Categoria(_matriz, 10, "Mercadorias");
        Categoria(_matriz, 20, "Aluguel");
        Categoria(_filial, 30, "Mercadorias");

        Pagar(_matriz, 5, 1000m, SituacaoConta.Pago, 10);
        Pagar(_matriz, 10, 500m, SituacaoConta.ParcialmentePago, 10);
        Pagar(_matriz, 15, 3000m, SituacaoConta.EmAberto, 20);
        Pagar(_matriz, 16, 999m, SituacaoConta.Cancelado, 20);
        Pagar(_matriz, 17, 777m, SituacaoConta.Devolvido, 10);
        Pagar(_filial, 20, 2000m, SituacaoConta.Pago, 30);
        Pagar(_filial, 21, 100m, SituacaoConta.Pago, null);
        Pagar(_filial, 22, 50m, SituacaoConta.Pago, null, conferida: false);
        Pagar(_filial, 23, 25m, SituacaoConta.Pago, 99);
        // Setembro e outra rede: fora do DRE de outubro
        _db.ContasPagar.Add(Conta(_matriz, new DateTime(2026, 9, 30), 4444m, SituacaoConta.Pago, 10));
        Pagar(_deOutraRede, 5, 8888m, SituacaoConta.Pago, null);

        Receber(_matriz, 8, 5000m, SituacaoConta.Pago);
        Receber(_matriz, 9, 700m, SituacaoConta.ParcialmentePago);
        Receber(_filial, 12, 1200m, SituacaoConta.EmAberto);
        Receber(_filial, 13, 300m, SituacaoConta.Cancelado);
        Receber(_deOutraRede, 8, 6666m, SituacaoConta.Pago);
        await _db.SaveChangesAsync();
    }

    private void Categoria(Empresa empresa, long erpId, string nome)
    {
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = empresa.Id, ErpId = erpId, Descricao = nome, Tipo = 1 });
    }

    private ContaPagarSincronizada Conta(Empresa empresa, DateTime vencimento, decimal valor, int situacao, long? categoria, bool conferida = true)
    {
        var conta = new ContaPagarSincronizada
        {
            EmpresaId = empresa.Id, ErpId = _erp++, Vencimento = vencimento, Valor = valor, Situacao = situacao,
            CategoriaErpId = categoria, FornecedorNome = "Fornecedor " + valor
        };
        if (conferida)
        {
            conta.CategoriaConferidaEm = DateTime.UtcNow;
        }
        return conta;
    }

    private void Pagar(Empresa empresa, int dia, decimal valor, int situacao, long? categoria, bool conferida = true)
    {
        _db.ContasPagar.Add(Conta(empresa, new DateTime(2026, 10, dia), valor, situacao, categoria, conferida));
    }

    private void Receber(Empresa empresa, int dia, decimal valor, int situacao)
    {
        _db.ContasReceber.Add(new ContaReceberSincronizada
        {
            EmpresaId = empresa.Id, ErpId = _erp++, Vencimento = new DateTime(2026, 10, dia), Valor = valor, Situacao = situacao
        });
    }

    private async Task<DreDto> DreDeOutubro(int? empresaId = null)
    {
        Resultado<DreDto> dre = await Servico().DreAsync(_rede.Id, Outubro, FimDeOutubro, empresaId, null, CancellationToken.None);
        Assert.True(dre.Sucesso, dre.Mensagem);
        return dre.Valor!;
    }

    private async Task<RealizadoPrevistoDto> RealizadoDeOutubro()
    {
        Resultado<RealizadoPrevistoDto> relatorio = await Servico().RealizadoPrevistoAsync(
            _rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        Assert.True(relatorio.Sucesso, relatorio.Mensagem);
        return relatorio.Valor!;
    }

    // ---------------------------------------------------------------- DRE

    [Fact]
    public async Task Dre_soma_exatamente_as_contas_pagas_do_mes_por_categoria()
    {
        await Cenario();

        DreDto dre = await DreDeOutubro();

        BlocoDreDto rede = dre.Consolidado;
        Assert.Equal(new[] { "Mercadorias", "Sem categoria", "A conferir", "Categoria não identificada" },
            rede.Despesas.Select(l => l.Nome).ToArray());
        Assert.Equal(3000m, rede.Despesas[0].Total);
        Assert.Equal(2, rede.Despesas[0].Quantidade);
        Assert.Equal(100m, rede.Despesas[1].Total);
        Assert.Equal(50m, rede.Despesas[2].Total);
        Assert.Equal(25m, rede.Despesas[3].Total);
        Assert.DoesNotContain(rede.Despesas, l => l.Nome == "Aluguel");

        // Igual à soma, direto no banco, das contas pagas de outubro da rede
        List<int> daRede = new List<int> { _matriz.Id, _filial.Id };
        decimal pagasNoBanco = _db.ContasPagar
            .Where(c => daRede.Contains(c.EmpresaId) && c.Situacao == SituacaoConta.Pago && c.Vencimento >= Outubro && c.Vencimento <= FimDeOutubro)
            .Sum(c => c.Valor);
        Assert.Equal(pagasNoBanco, rede.TotalDespesas.Total);
        Assert.Equal(3175m, rede.TotalDespesas.Total);
    }

    [Fact]
    public async Task Parcialmente_paga_em_aberto_devolvida_e_cancelada_nao_entram_no_dre()
    {
        await Cenario();

        DreDto dre = await DreDeOutubro();

        decimal todas = dre.Consolidado.Despesas.Sum(l => l.Total) + dre.Consolidado.Receitas.Sum(l => l.Total);
        Assert.Equal(3175m + 5000m, todas);
        Assert.DoesNotContain(dre.Consolidado.Despesas, l => l.Total == 500m || l.Total == 3000m + 1000m);
    }

    [Fact]
    public async Task Dre_receitas_numa_linha_e_resultado_por_empresa_que_soma_o_consolidado()
    {
        await Cenario();

        DreDto dre = await DreDeOutubro();

        Assert.True(dre.MostrarReceitas);
        LinhaDreDto recebimentos = Assert.Single(dre.Consolidado.Receitas);
        Assert.Equal("Recebimentos", recebimentos.Nome);
        Assert.Equal(5000m, recebimentos.Total);
        Assert.Equal(1825m, dre.Consolidado.Resultado.Total);

        EmpresaDreDto matriz = dre.Empresas.Single(e => e.EmpresaId == _matriz.Id);
        EmpresaDreDto filial = dre.Empresas.Single(e => e.EmpresaId == _filial.Id);
        Assert.Equal(1000m, matriz.Dre.TotalDespesas.Total);
        Assert.Equal(4000m, matriz.Dre.Resultado.Total);
        Assert.Equal(2175m, filial.Dre.TotalDespesas.Total);
        Assert.Equal(-2175m, filial.Dre.Resultado.Total);
        Assert.Equal(dre.Consolidado.Resultado.Total, dre.Empresas.Sum(e => e.Dre.Resultado.Total));
        Assert.DoesNotContain(dre.Empresas, e => e.Nome == "Loja Alheia");
    }

    [Fact]
    public async Task Dre_de_dois_meses_tem_uma_coluna_por_mes()
    {
        await Cenario();

        Resultado<DreDto> dre = await Servico().DreAsync(_rede.Id, new DateTime(2026, 9, 1), FimDeOutubro, null, null, CancellationToken.None);

        Assert.Equal(new[] { new DateTime(2026, 9, 1), Outubro }, dre.Valor!.Meses.ToArray());
        LinhaDreDto mercadorias = dre.Valor.Consolidado.Despesas.Single(l => l.Nome == "Mercadorias");
        Assert.Equal(new[] { 4444m, 3000m }, mercadorias.PorMes.ToArray());
        Assert.Equal(7444m, mercadorias.Total);
        Assert.Equal(new[] { -4444m, 1825m }, dre.Valor.Consolidado.Resultado.PorMes.ToArray());
    }

    [Fact]
    public async Task Rede_com_fluxo_de_caixa_desligado_mostra_so_as_despesas()
    {
        await Cenario(fluxoDeCaixa: false);

        DreDto dre = await DreDeOutubro();
        RealizadoPrevistoDto realizado = await RealizadoDeOutubro();

        Assert.False(dre.MostrarReceitas);
        Assert.Empty(dre.Consolidado.Receitas);
        Assert.Equal(0m, dre.Consolidado.TotalReceitas.Total);
        Assert.Equal(-3175m, dre.Consolidado.Resultado.Total);
        Assert.All(dre.Empresas, e => Assert.Empty(e.Dre.Receitas));
        Assert.False(realizado.MostrarEntradas);
        Assert.Null(realizado.Periodo.Entradas);
        Assert.All(realizado.Meses, m => Assert.Null(m.Entradas));

        Resultado<ArquivoExportado> planilha = await Servico().ExportarDreAsync(_rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        Assert.True(planilha.Sucesso);
        Assert.DoesNotContain("Recebimentos", TextoDoXlsx(planilha.Valor!.Conteudo));
    }

    [Fact]
    public async Task Filtro_por_empresa_e_empresa_de_outra_rede()
    {
        await Cenario();

        DreDto filial = await DreDeOutubro(_filial.Id);
        Resultado<DreDto> alheia = await Servico().DreAsync(_rede.Id, Outubro, FimDeOutubro, _deOutraRede.Id, null, CancellationToken.None);

        Assert.Equal(2175m, filial.Consolidado.TotalDespesas.Total);
        Assert.Equal(new[] { "Filial" }, filial.Empresas.Select(e => e.Nome).ToArray());
        Assert.Equal(TipoResultado.NaoEncontrado, alheia.Tipo);
    }

    [Fact]
    public async Task Periodo_padrao_e_o_mes_atual_e_mais_de_366_dias_e_recusado()
    {
        await Cenario();
        DateTime hoje = RelogioBrasil.Hoje();

        Resultado<DreDto> padrao = await Servico().DreAsync(_rede.Id, null, null, null, null, CancellationToken.None);
        Resultado<DreDto> longo = await Servico().DreAsync(_rede.Id, new DateTime(2025, 1, 1), new DateTime(2026, 1, 2), null, null, CancellationToken.None);
        Resultado<RealizadoPrevistoDto> invertido = await Servico().RealizadoPrevistoAsync(_rede.Id, FimDeOutubro, Outubro, null, null, CancellationToken.None);

        Assert.Equal(new DateTime(hoje.Year, hoje.Month, 1), padrao.Valor!.De);
        Assert.Equal(new DateTime(hoje.Year, hoje.Month, 1).AddMonths(1).AddDays(-1), padrao.Valor.Ate);
        Assert.Equal(TipoResultado.Invalido, longo.Tipo);
        Assert.Equal(TipoResultado.Invalido, invertido.Tipo);
    }

    // ---------------------------------------------------------------- realizado × previsto

    [Fact]
    public void Previsto_de_10_mil_e_realizado_de_12_mil_da_mais_2_mil_e_mais_20_por_cento()
    {
        LinhaRealizadoPrevistoDto linha = CalculoDre.Linha("Mercadorias", "categoria", 10000m, 12000m, 10);
        LinhaRealizadoPrevistoDto comLimite25 = CalculoDre.Linha("Mercadorias", "categoria", 10000m, 12000m, 25);
        LinhaRealizadoPrevistoDto noLimite = CalculoDre.Linha("Aluguel", "categoria", 10000m, 11000m, 10);
        LinhaRealizadoPrevistoDto semPrevisto = CalculoDre.Linha("Outros", "categoria", 0m, 300m, 10);

        Assert.Equal(2000m, linha.Diferenca);
        Assert.Equal(20.0m, linha.Percentual);
        Assert.True(linha.Destaque);
        Assert.False(comLimite25.Destaque);
        Assert.Equal(10.0m, noLimite.Percentual);
        Assert.False(noLimite.Destaque);
        Assert.Null(semPrevisto.Percentual);
        Assert.True(semPrevisto.Destaque);
    }

    [Fact]
    public async Task Previsto_e_tudo_que_vence_e_realizado_so_o_quitado_com_destaque_acima_do_limite()
    {
        await Cenario();

        RealizadoPrevistoDto relatorio = await RealizadoDeOutubro();

        Assert.Equal(10, relatorio.LimitePercentual);
        MesRealizadoPrevistoDto outubro = Assert.Single(relatorio.Meses);
        Assert.Equal(Outubro, outubro.Mes);
        LinhaRealizadoPrevistoDto mercadorias = outubro.Saidas.Single(l => l.Nome == "Mercadorias");
        // 1.000 pago + 500 parcial + 2.000 pago (devolvida de 777 fora); realizado só o quitado
        Assert.Equal(3500m, mercadorias.Previsto);
        Assert.Equal(3000m, mercadorias.Realizado);
        Assert.Equal(-500m, mercadorias.Diferenca);
        Assert.Equal(-14.3m, mercadorias.Percentual);
        Assert.True(mercadorias.Destaque);
        LinhaRealizadoPrevistoDto aluguel = outubro.Saidas.Single(l => l.Nome == "Aluguel");
        Assert.Equal(3000m, aluguel.Previsto);
        Assert.Equal(0m, aluguel.Realizado);
        Assert.Equal(-100.0m, aluguel.Percentual);
        Assert.Equal(6675m, outubro.TotalSaidas.Previsto);
        Assert.Equal(3175m, outubro.TotalSaidas.Realizado);
        Assert.Equal(6900m, outubro.Entradas!.Previsto);
        Assert.Equal(5000m, outubro.Entradas.Realizado);
        Assert.Equal(outubro.TotalSaidas.Previsto, relatorio.Periodo.TotalSaidas.Previsto);
    }

    [Fact]
    public async Task Limite_da_rede_muda_o_destaque_e_so_aceita_1_a_100()
    {
        await Cenario();

        Resultado<LimiteDesvioDto> zero = await Servico().AlterarLimiteAsync(_rede.Id, new LimiteDesvioDto { Percentual = 0 }, CancellationToken.None);
        Resultado<LimiteDesvioDto> vinte = await Servico().AlterarLimiteAsync(_rede.Id, new LimiteDesvioDto { Percentual = 20 }, CancellationToken.None);
        RealizadoPrevistoDto relatorio = await RealizadoDeOutubro();

        Assert.Equal(TipoResultado.Invalido, zero.Tipo);
        Assert.Equal(20, vinte.Valor!.Percentual);
        Assert.Equal(20, relatorio.LimitePercentual);
        Assert.False(relatorio.Meses[0].Saidas.Single(l => l.Nome == "Mercadorias").Destaque);
        Assert.Equal(10, _db.Clientes.Find(_outraRede.Id)!.LimiteDesvioPercentual);
    }

    [Fact]
    public async Task Planilhas_trazem_as_linhas_e_o_destaque()
    {
        await Cenario();

        Resultado<ArquivoExportado> dre = await Servico().ExportarDreAsync(_rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        Resultado<ArquivoExportado> realizado = await Servico().ExportarRealizadoPrevistoAsync(_rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);

        string textoDre = TextoDoXlsx(dre.Valor!.Conteudo);
        string textoRealizado = TextoDoXlsx(realizado.Valor!.Conteudo);
        Assert.Equal("previsio-dre-2026-10-01-a-2026-10-31.xlsx", dre.Valor.Nome);
        Assert.Contains("Mercadorias", textoDre);
        Assert.Contains("Recebimentos", textoDre);
        Assert.Contains("DRE por empresa", textoDre);
        Assert.Contains("Acima do limite", textoRealizado);
        Assert.Contains("Período", textoRealizado);
        Assert.DoesNotContain("Loja Alheia", textoDre);
    }

    // ---------------------------------------------------------------- isolamento

    private RelatoriosController Controller(ControllerContext usuario)
    {
        var controller = new RelatoriosController(ServicosDeTeste.Dossie(_db), ServicosDeTeste.EscopoClienteFinal(_db), Servico());
        controller.ControllerContext = usuario;
        return controller;
    }

    [Fact]
    public async Task Usuario_de_outra_rede_nao_ve_o_dre_nem_o_realizado_e_cliente_nao_muda_o_limite()
    {
        await Cenario();
        RelatoriosController alheio = Controller(UsuarioDeTeste.DoCliente(_outraRede.Id));

        ActionResult<DreDto> dre = await alheio.Dre(_rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        ActionResult<RealizadoPrevistoDto> realizado = await alheio.RealizadoPrevisto(_rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        IActionResult planilha = await alheio.ExportarDre(_rede.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        ActionResult<DreDto> empresaAlheia = await Controller(UsuarioDeTeste.DoCliente(_rede.Id))
            .Dre(_rede.Id, Outubro, FimDeOutubro, _deOutraRede.Id, null, CancellationToken.None);
        ActionResult<LimiteDesvioDto> limite = await alheio.AlterarLimite(_rede.Id, new LimiteDesvioDto { Percentual = 30 }, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(dre.Result);
        Assert.IsType<NotFoundObjectResult>(realizado.Result);
        Assert.IsType<NotFoundObjectResult>(planilha);
        Assert.IsType<NotFoundObjectResult>(empresaAlheia.Result);
        Assert.IsType<NotFoundObjectResult>(limite.Result);
        Assert.Equal(10, _db.Clientes.Find(_rede.Id)!.LimiteDesvioPercentual);
    }

    [Fact]
    public async Task Cliente_final_do_bpo_ve_so_o_dele_e_empresa_de_outro_cliente_final_da_403()
    {
        CenarioBpo bpo = await CenarioBpo.CriarAsync(_db, Outubro.AddDays(10));
        foreach (ContaPagarSincronizada conta in _db.ContasPagar)
        {
            conta.Situacao = SituacaoConta.Pago;
            conta.CategoriaConferidaEm = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync();
        RelatoriosController alfa = Controller(UsuarioDeTeste.DoClienteFinal(bpo.Bpo.Id, bpo.Alfa.Id, bpo.UsuarioAlfa.Id));

        ActionResult<DreDto> dre = await alfa.Dre(bpo.Bpo.Id, Outubro, FimDeOutubro, null, null, CancellationToken.None);
        ActionResult<DreDto> deBeta = await alfa.Dre(bpo.Bpo.Id, Outubro, FimDeOutubro, null, bpo.Beta.Id, CancellationToken.None);
        ActionResult<RealizadoPrevistoDto> empresaDeBeta = await alfa.RealizadoPrevisto(bpo.Bpo.Id, Outubro, FimDeOutubro, bpo.B1.Id, null, CancellationToken.None);

        Assert.Equal("Auto Peças Alfa", dre.Value!.ClienteFinalNome);
        Assert.Equal(new[] { "Alfa Filial", "Alfa Matriz" }, dre.Value.Empresas.Select(e => e.Nome).OrderBy(n => n).ToArray());
        Assert.Equal(CenarioBpo.ValorA1 + CenarioBpo.ValorA2, dre.Value.Consolidado.TotalDespesas.Total);
        Assert.IsType<ForbidResult>(deBeta.Result);
        Assert.IsType<ForbidResult>(empresaDeBeta.Result);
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
}
