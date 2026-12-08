using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Relatorios;
using Previsio.Core.Entidades;
using Previsio.Core.Painel;
using Previsio.Core.Painel.Modelos;
using Xunit;

namespace Previsio.Tests.Aplicacao.Relatorios;

public class CalculoDossieSaldoInicialTests
{
    private static readonly DateTime Hoje = new DateTime(2026, 12, 8);

    private static ResumoPainel Resumo(bool fluxo, decimal saldoInicial, params (decimal Entradas, decimal Saidas)[] semanas)
    {
        var resumo = new ResumoPainel();
        resumo.Inicio = Hoje;
        resumo.Fim = Hoje.AddDays(7 * semanas.Length - 1);
        resumo.FluxoCaixaAtivo = fluxo;
        resumo.SaldoInicial = saldoInicial;
        resumo.SaldoInicialInformado = saldoInicial != 0m;
        resumo.SaldoInicialData = Hoje;
        for (int i = 0; i < semanas.Length; i++)
        {
            resumo.Semanas.Add(new TotalSemana
            {
                Inicio = Hoje.AddDays(7 * i), Fim = Hoje.AddDays(7 * i + 6), Entradas = semanas[i].Entradas, Valor = semanas[i].Saidas
            });
        }
        return resumo;
    }

    [Fact]
    public void Projecao_parte_do_saldo_inicial()
    {
        ResumoPainel resumo = Resumo(true, 10000m, (0m, 12000m), (0m, 1000m));

        ProjecaoCaixaDto projecao = CalculoDossie.Projecao(resumo, 1.5m);

        Assert.Equal(new decimal[] { -2000m, -3000m }, projecao.Semanas.Select(s => s.SaldoAcumulado).ToArray());
        Assert.Equal(10000m, projecao.SaldoInicial);
        Assert.Equal(Hoje, projecao.SaldoInicialData);
        Assert.Equal(-3000m, projecao.SaldoFinal);
        Assert.Equal(-13000m, projecao.Saldo);
    }

    [Fact]
    public void Saldo_inicial_adia_a_semana_em_que_fica_negativo()
    {
        // Sem saldo: negativo já na 1ª semana; com 10 mil, só na 3ª
        ResumoPainel semSaldo = Resumo(true, 0m, (1000m, 5000m), (1000m, 5000m), (1000m, 5000m));
        ResumoPainel comSaldo = Resumo(true, 10000m, (1000m, 5000m), (1000m, 5000m), (1000m, 5000m));

        ProjecaoCaixaDto sem = CalculoDossie.Projecao(semSaldo, 1.5m);
        ProjecaoCaixaDto com = CalculoDossie.Projecao(comSaldo, 1.5m);

        Assert.Equal(Hoje, sem.SaldoNegativoEm);
        Assert.Equal(Hoje.AddDays(14), com.SaldoNegativoEm);
        Assert.Equal(new[] { false, false, true }, com.Semanas.Select(s => s.SaldoFicaNegativo).ToArray());
        Assert.Equal(-2000m, com.MenorSaldoAcumulado);
        Assert.Equal(Hoje.AddDays(14), com.SemanaMenorSaldo);
    }

    [Fact]
    public void Saldo_inicial_negativo_entra_na_menor_semana()
    {
        ResumoPainel resumo = Resumo(true, -500m, (2000m, 0m), (0m, 100m));

        ProjecaoCaixaDto projecao = CalculoDossie.Projecao(resumo, 1.5m);

        Assert.Equal(new decimal[] { 1500m, 1400m }, projecao.Semanas.Select(s => s.SaldoAcumulado).ToArray());
        Assert.Null(projecao.SaldoNegativoEm);
        Assert.Equal(1400m, projecao.MenorSaldoAcumulado);
    }

    [Fact]
    public void Semanas_criticas_e_totais_nao_mudam_com_o_saldo_inicial()
    {
        ResumoPainel semSaldo = Resumo(true, 0m, (1000m, 500m), (200m, 2000m), (900m, 500m));
        ResumoPainel comSaldo = Resumo(true, 50000m, (1000m, 500m), (200m, 2000m), (900m, 500m));

        ProjecaoCaixaDto sem = CalculoDossie.Projecao(semSaldo, 1.5m);
        ProjecaoCaixaDto com = CalculoDossie.Projecao(comSaldo, 1.5m);

        Assert.Equal(sem.Semanas.Select(s => s.Critica), com.Semanas.Select(s => s.Critica));
        Assert.Equal(sem.MediaSaidasSemana, com.MediaSaidasSemana);
        Assert.Equal(sem.TotalEntradas, com.TotalEntradas);
        Assert.Equal(sem.TotalSaidas, com.TotalSaidas);
        Assert.Equal(sem.Saldo, com.Saldo);
        Assert.Equal(sem.Semanas.Select(s => s.SaldoAcumulado + 50000m), com.Semanas.Select(s => s.SaldoAcumulado));
    }

    [Fact]
    public void Sem_fluxo_de_caixa_continua_sem_marcar_saldo_negativo()
    {
        ResumoPainel resumo = Resumo(false, 1000m, (0m, 5000m));

        ProjecaoCaixaDto projecao = CalculoDossie.Projecao(resumo, 1.5m);

        Assert.Equal(-4000m, projecao.Semanas[0].SaldoAcumulado);
        Assert.Null(projecao.SaldoNegativoEm);
    }

    [Fact]
    public void Cabecalho_da_empresa_traz_o_saldo_dela_ou_o_aviso()
    {
        var resumo = new ResumoPainel();
        resumo.Empresas.Add(new TotalEmpresa { EmpresaId = 1, SaldoAcumulado = -2000m });
        resumo.Empresas.Add(new TotalEmpresa { EmpresaId = 2, SaldoAcumulado = -700m });

        EmpresaDossieDto comSaldo = CalculoDossie.EmpresaDoCabecalho(
            new Empresa { Id = 1, Nome = "Centro", SaldoInicial = 10000m, SaldoInicialData = Hoje }, resumo);
        EmpresaDossieDto semSaldo = CalculoDossie.EmpresaDoCabecalho(new Empresa { Id = 2, Nome = "Bairro" }, resumo);

        Assert.Equal(10000m, comSaldo.SaldoInicial);
        Assert.Equal(Hoje, comSaldo.SaldoInicialData);
        Assert.Equal(-2000m, comSaldo.SaldoAcumulado);
        Assert.Null(comSaldo.AvisoSaldoInicial);
        Assert.Null(semSaldo.SaldoInicial);
        Assert.False(semSaldo.SaldoInicialInformado);
        Assert.Equal(SaldoInicialProjecao.AvisoNaoInformado, semSaldo.AvisoSaldoInicial);
        Assert.Equal(-700m, semSaldo.SaldoAcumulado);
    }

    [Fact]
    public void Planilha_mostra_o_saldo_inicial_e_a_data_ou_o_aviso()
    {
        var com = new ProjecaoCaixaDto { SaldoInicial = 10000m, SaldoInicialInformado = true, SaldoInicialData = Hoje };
        var sem = new ProjecaoCaixaDto { AvisoSaldoInicial = SaldoInicialProjecao.AvisoNaoInformado };

        Assert.Equal("Saldo inicial em 08/12/2026", PlanilhaDossie.TextoSaldoInicial(com));
        Assert.Equal(SaldoInicialProjecao.AvisoNaoInformado, PlanilhaDossie.TextoSaldoInicial(sem));
    }
}
