using Previsio.Core.Entidades;
using Previsio.Core.Painel;
using Previsio.Core.Painel.Modelos;
using Xunit;

namespace Previsio.Tests.Core.Painel;

/// <summary>
/// Saldo inicial por empresa: ponto de partida do saldo acumulado da rede e de cada empresa.
/// </summary>
public class CalculadoraPainelSaldoInicialTests
{
    private static readonly DateTime Hoje = new DateTime(2026, 12, 8);

    private static ContaPagarSincronizada Pagar(int empresaId, int dias, decimal valor)
    {
        return new ContaPagarSincronizada
        {
            EmpresaId = empresaId, Vencimento = Hoje.AddDays(dias), Valor = valor, Situacao = SituacaoConta.EmAberto
        };
    }

    private static ContaReceberSincronizada Receber(int empresaId, int dias, decimal valor)
    {
        return new ContaReceberSincronizada
        {
            EmpresaId = empresaId, Vencimento = Hoje.AddDays(dias), Valor = valor, Situacao = SituacaoConta.EmAberto
        };
    }

    private static Empresa Empresa(int id, decimal? saldo, DateTime? data)
    {
        return new Empresa { Id = id, Nome = "Loja " + id, Cnpj = "1122233300018" + id, SaldoInicial = saldo, SaldoInicialData = data };
    }

    private static ResumoPainel Calcular(List<Empresa> empresas, List<ContaPagarSincronizada> contas)
    {
        return new CalculadoraPainel().Calcular(Hoje, 30, empresas, contas, new List<NotaFiscal>());
    }

    [Fact]
    public void Saldo_de_10_mil_e_saidas_de_12_mil_na_semana_1_fica_em_menos_2_mil()
    {
        var empresas = new List<Empresa> { Empresa(1, 10000m, Hoje) };
        var contas = new List<ContaPagarSincronizada> { Pagar(1, 2, 12000m) };

        ResumoPainel resumo = Calcular(empresas, contas);

        Assert.Equal(-2000m, resumo.Semanas[0].SaldoAcumulado);
        Assert.Equal(-2000m, resumo.SaldoAcumuladoFinal);
        Assert.Equal(10000m, resumo.SaldoInicial);
        Assert.Equal(Hoje, resumo.SaldoInicialData);
        Assert.True(resumo.SaldoInicialInformado);
        Assert.Null(resumo.AvisoSaldoInicial);

        TotalEmpresa loja = resumo.Empresas.Single();
        Assert.Equal(-2000m, loja.SaldoAcumulado);
        Assert.Equal(10000m, loja.SaldoInicial);
        Assert.Null(loja.AvisoSaldoInicial);
    }

    [Fact]
    public void Sem_saldo_informado_parte_de_zero_e_avisa()
    {
        var empresas = new List<Empresa> { Empresa(1, null, null) };
        var contas = new List<ContaPagarSincronizada> { Pagar(1, 2, 12000m), Pagar(1, 9, 500m) };

        ResumoPainel resumo = Calcular(empresas, contas);

        Assert.Equal(new decimal[] { -12000m, -12500m, -12500m, -12500m, -12500m }, resumo.Semanas.Select(s => s.SaldoAcumulado).ToArray());
        Assert.Equal(0m, resumo.SaldoInicial);
        Assert.False(resumo.SaldoInicialInformado);
        Assert.Null(resumo.SaldoInicialData);
        Assert.Equal(SaldoInicialProjecao.AvisoNaoInformado, resumo.AvisoSaldoInicial);
        Assert.Equal("Saldo inicial não informado — projeção parte de zero", resumo.AvisoSaldoInicial);

        TotalEmpresa loja = resumo.Empresas.Single();
        Assert.Null(loja.SaldoInicial);
        Assert.False(loja.SaldoInicialInformado);
        Assert.Equal(SaldoInicialProjecao.AvisoNaoInformado, loja.AvisoSaldoInicial);
        Assert.Equal(-12500m, loja.SaldoAcumulado);
    }

    [Fact]
    public void Saldo_inicial_negativo_comeca_abaixo_de_zero()
    {
        var empresas = new List<Empresa> { Empresa(1, -3000m, Hoje.AddDays(-1)) };
        var contas = new List<ContaPagarSincronizada> { Pagar(1, 8, 1000m) };

        ResumoPainel resumo = Calcular(empresas, contas);

        // Semana 1 sem contas: o acumulado já é o saldo negativo
        Assert.Equal(-3000m, resumo.Semanas[0].SaldoAcumulado);
        Assert.Equal(-4000m, resumo.Semanas[1].SaldoAcumulado);
        Assert.Equal(-4000m, resumo.Empresas.Single().SaldoAcumulado);
        Assert.Equal(Hoje.AddDays(-1), resumo.Empresas.Single().SaldoInicialData);
    }

    [Fact]
    public void Rede_soma_os_saldos_e_cada_empresa_fica_com_o_seu()
    {
        var empresas = new List<Empresa> { Empresa(1, 10000m, Hoje), Empresa(2, 500m, Hoje) };
        var contas = new List<ContaPagarSincronizada> { Pagar(1, 1, 4000m), Pagar(2, 1, 2000m) };

        ResumoPainel resumo = Calcular(empresas, contas);

        Assert.Equal(10500m, resumo.SaldoInicial);
        Assert.Equal(4500m, resumo.Semanas[0].SaldoAcumulado);
        // O saldo de uma loja não cobre as contas da outra
        Assert.Equal(6000m, resumo.Empresas.Single(e => e.EmpresaId == 1).SaldoAcumulado);
        Assert.Equal(-1500m, resumo.Empresas.Single(e => e.EmpresaId == 2).SaldoAcumulado);
    }

    [Fact]
    public void Rede_com_uma_empresa_sem_saldo_soma_as_informadas_e_avisa_quantas_faltam()
    {
        var empresas = new List<Empresa> { Empresa(1, 10000m, Hoje), Empresa(2, null, null), Empresa(3, null, null) };

        ResumoPainel resumo = Calcular(empresas, new List<ContaPagarSincronizada> { Pagar(2, 1, 1000m) });

        Assert.Equal(10000m, resumo.SaldoInicial);
        Assert.True(resumo.SaldoInicialInformado);
        Assert.Equal(2, resumo.EmpresasSemSaldoInicial);
        Assert.Equal("2 empresas sem saldo inicial informado — entram como zero na projeção", resumo.AvisoSaldoInicial);
        Assert.Equal(9000m, resumo.SaldoAcumuladoFinal);
        Assert.Equal(-1000m, resumo.Empresas.Single(e => e.EmpresaId == 2).SaldoAcumulado);
    }

    [Fact]
    public void Datas_diferentes_nao_viram_uma_data_da_rede()
    {
        var empresas = new List<Empresa> { Empresa(1, 100m, Hoje), Empresa(2, 200m, Hoje.AddDays(-3)) };

        ResumoPainel resumo = Calcular(empresas, new List<ContaPagarSincronizada>());

        Assert.Null(resumo.SaldoInicialData);
        Assert.Equal(Hoje.AddDays(-3), resumo.Empresas.Single(e => e.EmpresaId == 2).SaldoInicialData);
    }

    [Fact]
    public void Com_fluxo_de_caixa_as_entradas_somam_ao_saldo_inicial()
    {
        var empresas = new List<Empresa> { Empresa(1, 10000m, Hoje) };
        var calculadora = new CalculadoraPainel();
        ResumoPainel resumo = calculadora.Calcular(Hoje, 30, empresas, new List<ContaPagarSincronizada> { Pagar(1, 2, 12000m) }, new List<NotaFiscal>());

        calculadora.AplicarEntradas(resumo, new List<ContaReceberSincronizada> { Receber(1, 3, 1500m) });

        Assert.Equal(-500m, resumo.Semanas[0].SaldoAcumulado);
        Assert.Equal(-10500m, resumo.Semanas[0].Saldo);
        Assert.Equal(-500m, resumo.Empresas.Single().SaldoAcumulado);
        Assert.Equal(-500m, resumo.SaldoAcumuladoFinal);
        // O saldo do período continua sendo só entradas - saídas
        Assert.Equal(-10500m, resumo.SaldoPeriodo);
    }

    [Fact]
    public void Saldo_inicial_nao_mexe_em_vencimentos_nem_no_total_do_periodo()
    {
        var contas = new List<ContaPagarSincronizada> { Pagar(1, 2, 12000m), Pagar(1, 8, 300m) };
        ResumoPainel sem = Calcular(new List<Empresa> { Empresa(1, null, null) }, contas);
        ResumoPainel com = Calcular(new List<Empresa> { Empresa(1, 10000m, Hoje) }, contas);

        Assert.Equal(sem.TotalPeriodo, com.TotalPeriodo);
        Assert.Equal(sem.TotalSemanaAtual, com.TotalSemanaAtual);
        Assert.Equal(sem.Semanas.Select(s => s.Valor), com.Semanas.Select(s => s.Valor));
        Assert.Equal(sem.Semanas.Select(s => s.Saldo), com.Semanas.Select(s => s.Saldo));
        Assert.Equal(sem.Empresas.Single().ProximoVencimento, com.Empresas.Single().ProximoVencimento);
    }
}
