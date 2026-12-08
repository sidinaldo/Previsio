using Previsio.Core.Entidades;

namespace Previsio.Core.Painel;

/// <summary>
/// Saldo inicial das empresas na projeção: a soma da rede, a data e o aviso quando falta informar.
/// Empresa sem saldo informado entra como zero; o aviso deixa isso à vista em vez de inventar valor.
/// </summary>
public static class SaldoInicialProjecao
{
    public const string AvisoNaoInformado = "Saldo inicial não informado — projeção parte de zero";

    public static decimal Soma(IEnumerable<Empresa> empresas)
    {
        decimal soma = 0m;
        foreach (Empresa empresa in empresas)
        {
            if (empresa.SaldoInicial.HasValue)
            {
                soma = soma + empresa.SaldoInicial.Value;
            }
        }
        return soma;
    }

    /// <summary>
    /// A data comum dos saldos informados; nula quando nenhuma empresa informou ou quando as datas diferem.
    /// </summary>
    public static DateTime? DataComum(IEnumerable<Empresa> empresas)
    {
        List<DateTime> datas = empresas
            .Where(e => e.SaldoInicial.HasValue && e.SaldoInicialData.HasValue)
            .Select(e => e.SaldoInicialData!.Value.Date)
            .Distinct()
            .ToList();
        if (datas.Count == 1)
        {
            return datas[0];
        }
        return null;
    }

    /// <summary>
    /// Aviso da rede: nenhuma empresa informou (a projeção parte de zero) ou algumas não informaram
    /// (essas entram como zero). Nulo quando todas informaram.
    /// </summary>
    public static string? AvisoDaRede(IList<Empresa> empresas)
    {
        int sem = empresas.Count(e => !e.SaldoInicial.HasValue);
        if (sem == 0)
        {
            return null;
        }
        if (sem == empresas.Count)
        {
            return AvisoNaoInformado;
        }
        if (sem == 1)
        {
            return "1 empresa sem saldo inicial informado — entra como zero na projeção";
        }
        return sem + " empresas sem saldo inicial informado — entram como zero na projeção";
    }

    public static string? AvisoDaEmpresa(Empresa empresa)
    {
        if (empresa.SaldoInicial.HasValue)
        {
            return null;
        }
        return AvisoNaoInformado;
    }
}
