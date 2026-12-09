using Previsio.Aplicacao.Dtos;
using Previsio.Core.Entidades;
using Previsio.Core.Painel.Modelos;

namespace Previsio.Aplicacao.Relatorios;

/// <summary>
/// Contas do DRE e do realizado × previsto, pelo regime de vencimento (o Previsio não guarda a data
/// nem o valor do pagamento, só o vencimento e a situação vindos do ERP):
/// - DRE: só as contas pagas (despesas) e recebidas (receitas) que vencem no período;
/// - previsto: em aberto, paga e parcialmente paga; realizado: só a paga. A parcialmente paga fica
///   no previsto até ser quitada, para nunca contar duas vezes. Devolvida e cancelada não entram.
/// Categoria: pelo nome no ERP de cada empresa (o mesmo do Dossiê); receitas não têm categoria no
/// Previsio e vão numa linha só, "Recebimentos".
/// </summary>
public static class CalculoDre
{
    public const string NomeRecebimentos = "Recebimentos";
    public const string TipoRecebimentos = "recebimentos";
    public const string TipoTotal = "total";
    public const string NomeSemCategoria = "Sem categoria";
    public const string NomeAConferir = "A conferir";

    // Ordem fixa das linhas especiais, depois das categorias
    private static readonly string[] TiposEspeciais =
    {
        TotalCategoria.TipoSem, TotalCategoria.TipoAConferir, TotalCategoria.TipoNaoIdentificada
    };

    /// <summary>Entra no DRE e no realizado: só a conta quitada.</summary>
    public static bool Realizada(int situacao)
    {
        return situacao == SituacaoConta.Pago;
    }

    /// <summary>Entra no previsto: em aberto, paga ou parcialmente paga (devolvida e cancelada não saem do caixa).</summary>
    public static bool Prevista(int situacao)
    {
        return situacao == SituacaoConta.EmAberto || situacao == SituacaoConta.Pago || situacao == SituacaoConta.ParcialmentePago;
    }

    /// <summary>O primeiro dia de cada mês entre "de" e "ate".</summary>
    public static List<DateTime> Meses(DateTime de, DateTime ate)
    {
        var meses = new List<DateTime>();
        DateTime mes = new DateTime(de.Year, de.Month, 1);
        DateTime ultimo = new DateTime(ate.Year, ate.Month, 1);
        while (mes <= ultimo)
        {
            meses.Add(mes);
            mes = mes.AddMonths(1);
        }
        return meses;
    }

    /// <summary>
    /// A categoria da conta a pagar, como no Dossiê: o nome no ERP da empresa; "A conferir" enquanto a
    /// categoria não foi buscada; "Sem categoria" quando o ERP não tem; "não identificada" quando o id
    /// não está na lista de categorias da empresa.
    /// </summary>
    public static string Categoria(ContaPagarSincronizada conta, IDictionary<string, string> nomes, out string tipo)
    {
        if (!conta.CategoriaConferidaEm.HasValue)
        {
            tipo = TotalCategoria.TipoAConferir;
            return NomeAConferir;
        }
        if (!conta.CategoriaErpId.HasValue)
        {
            tipo = TotalCategoria.TipoSem;
            return NomeSemCategoria;
        }
        string? nome;
        if (nomes.TryGetValue(conta.EmpresaId + ":" + conta.CategoriaErpId.Value, out nome))
        {
            tipo = TotalCategoria.TipoCategoria;
            return nome.Trim();
        }
        tipo = TotalCategoria.TipoNaoIdentificada;
        return TotalCategoria.NomeNaoIdentificada;
    }

    /// <summary>
    /// Receitas − Despesas = Resultado de um recorte. "receber" nulo = a rede não mostra contas a
    /// receber: o bloco fica só com as despesas. Contas fora do período ou não quitadas são ignoradas.
    /// </summary>
    public static BlocoDreDto Bloco(
        IList<ContaPagarSincronizada> pagar, IList<ContaReceberSincronizada>? receber,
        IDictionary<string, string> nomes, List<DateTime> meses)
    {
        var bloco = new BlocoDreDto();

        var despesas = new Dictionary<string, LinhaDreDto>(StringComparer.OrdinalIgnoreCase);
        foreach (ContaPagarSincronizada conta in pagar)
        {
            int indice = IndiceDoMes(meses, conta.Vencimento);
            if (!Realizada(conta.Situacao) || indice < 0)
            {
                continue;
            }
            string tipo;
            string nome = Categoria(conta, nomes, out tipo);
            Somar(despesas, nome, tipo, meses.Count, indice, conta.Valor);
        }
        bloco.Despesas = Ordenar(despesas.Values);
        bloco.TotalDespesas = Total("Total de despesas", bloco.Despesas, meses.Count);

        if (receber != null)
        {
            var receitas = new Dictionary<string, LinhaDreDto>();
            foreach (ContaReceberSincronizada conta in receber)
            {
                int indice = IndiceDoMes(meses, conta.Vencimento);
                if (!Realizada(conta.Situacao) || indice < 0)
                {
                    continue;
                }
                Somar(receitas, NomeRecebimentos, TipoRecebimentos, meses.Count, indice, conta.Valor);
            }
            bloco.Receitas = receitas.Values.ToList();
        }
        bloco.TotalReceitas = Total("Total de receitas", bloco.Receitas, meses.Count);

        var resultado = new LinhaDreDto();
        resultado.Nome = "Resultado";
        resultado.Tipo = TipoTotal;
        resultado.Total = bloco.TotalReceitas.Total - bloco.TotalDespesas.Total;
        for (int i = 0; i < meses.Count; i++)
        {
            resultado.PorMes.Add(bloco.TotalReceitas.PorMes[i] - bloco.TotalDespesas.PorMes[i]);
        }
        bloco.Resultado = resultado;
        return bloco;
    }

    /// <summary>
    /// Realizado × previsto de um mês (ou do período, com "mes" nulo): as contas já vêm do recorte e
    /// do período. "receber" nulo = a rede não mostra contas a receber.
    /// </summary>
    public static MesRealizadoPrevistoDto RealizadoPrevisto(
        DateTime? mes, IList<ContaPagarSincronizada> pagar, IList<ContaReceberSincronizada>? receber,
        IDictionary<string, string> nomes, int limitePercentual)
    {
        var resposta = new MesRealizadoPrevistoDto();
        resposta.Mes = mes;

        var previsto = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var realizado = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var tipos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (ContaPagarSincronizada conta in pagar)
        {
            if (!Prevista(conta.Situacao) || !NoMes(mes, conta.Vencimento))
            {
                continue;
            }
            string tipo;
            string nome = Categoria(conta, nomes, out tipo);
            if (!tipos.ContainsKey(nome))
            {
                tipos[nome] = tipo;
                previsto[nome] = 0m;
                realizado[nome] = 0m;
            }
            previsto[nome] = previsto[nome] + conta.Valor;
            if (Realizada(conta.Situacao))
            {
                realizado[nome] = realizado[nome] + conta.Valor;
            }
        }

        var linhas = new List<LinhaRealizadoPrevistoDto>();
        foreach (string nome in tipos.Keys)
        {
            linhas.Add(Linha(nome, tipos[nome], previsto[nome], realizado[nome], limitePercentual));
        }
        resposta.Saidas = OrdenarRealizado(linhas);
        resposta.TotalSaidas = Linha("Total de saídas", TipoTotal, linhas.Sum(l => l.Previsto), linhas.Sum(l => l.Realizado), limitePercentual);

        if (receber != null)
        {
            decimal previstoEntradas = 0m;
            decimal recebido = 0m;
            foreach (ContaReceberSincronizada conta in receber)
            {
                if (!Prevista(conta.Situacao) || !NoMes(mes, conta.Vencimento))
                {
                    continue;
                }
                previstoEntradas = previstoEntradas + conta.Valor;
                if (Realizada(conta.Situacao))
                {
                    recebido = recebido + conta.Valor;
                }
            }
            resposta.Entradas = Linha(NomeRecebimentos, TipoRecebimentos, previstoEntradas, recebido, limitePercentual);
        }
        return resposta;
    }

    /// <summary>
    /// Diferença = realizado − previsto; percentual = diferença ÷ previsto × 100, com 1 casa
    /// (nulo sem previsto). Destaque quando o desvio, em módulo, passa do limite; sem previsto,
    /// qualquer realizado é destaque.
    /// </summary>
    public static LinhaRealizadoPrevistoDto Linha(string nome, string tipo, decimal previsto, decimal realizado, int limitePercentual)
    {
        var linha = new LinhaRealizadoPrevistoDto();
        linha.Nome = nome;
        linha.Tipo = tipo;
        linha.Previsto = previsto;
        linha.Realizado = realizado;
        linha.Diferenca = realizado - previsto;
        if (previsto != 0m)
        {
            linha.Percentual = Math.Round(linha.Diferenca / previsto * 100m, 1, MidpointRounding.AwayFromZero);
            linha.Destaque = Math.Abs(linha.Percentual.Value) > limitePercentual;
        }
        else
        {
            linha.Percentual = null;
            linha.Destaque = realizado != 0m;
        }
        return linha;
    }

    private static bool NoMes(DateTime? mes, DateTime vencimento)
    {
        if (!mes.HasValue)
        {
            return true;
        }
        return vencimento.Year == mes.Value.Year && vencimento.Month == mes.Value.Month;
    }

    private static int IndiceDoMes(List<DateTime> meses, DateTime data)
    {
        for (int i = 0; i < meses.Count; i++)
        {
            if (meses[i].Year == data.Year && meses[i].Month == data.Month)
            {
                return i;
            }
        }
        return -1;
    }

    private static void Somar(Dictionary<string, LinhaDreDto> linhas, string nome, string tipo, int meses, int indice, decimal valor)
    {
        LinhaDreDto? linha;
        if (!linhas.TryGetValue(nome, out linha))
        {
            linha = new LinhaDreDto();
            linha.Nome = nome;
            linha.Tipo = tipo;
            for (int i = 0; i < meses; i++)
            {
                linha.PorMes.Add(0m);
            }
            linhas[nome] = linha;
        }
        linha.Total = linha.Total + valor;
        linha.Quantidade = linha.Quantidade + 1;
        linha.PorMes[indice] = linha.PorMes[indice] + valor;
    }

    private static LinhaDreDto Total(string nome, List<LinhaDreDto> linhas, int meses)
    {
        var total = new LinhaDreDto();
        total.Nome = nome;
        total.Tipo = TipoTotal;
        total.Total = linhas.Sum(l => l.Total);
        total.Quantidade = linhas.Sum(l => l.Quantidade);
        for (int i = 0; i < meses; i++)
        {
            total.PorMes.Add(linhas.Sum(l => l.PorMes[i]));
        }
        return total;
    }

    // Categorias do maior para o menor; as especiais no fim, sempre na mesma ordem
    private static List<LinhaDreDto> Ordenar(IEnumerable<LinhaDreDto> linhas)
    {
        List<LinhaDreDto> ordenadas = linhas.Where(l => l.Tipo == TotalCategoria.TipoCategoria)
            .OrderByDescending(l => l.Total).ThenBy(l => l.Nome).ToList();
        foreach (string tipo in TiposEspeciais)
        {
            ordenadas.AddRange(linhas.Where(l => l.Tipo == tipo));
        }
        return ordenadas;
    }

    private static List<LinhaRealizadoPrevistoDto> OrdenarRealizado(List<LinhaRealizadoPrevistoDto> linhas)
    {
        List<LinhaRealizadoPrevistoDto> ordenadas = linhas.Where(l => l.Tipo == TotalCategoria.TipoCategoria)
            .OrderByDescending(l => l.Previsto).ThenBy(l => l.Nome).ToList();
        foreach (string tipo in TiposEspeciais)
        {
            ordenadas.AddRange(linhas.Where(l => l.Tipo == tipo));
        }
        return ordenadas;
    }
}
