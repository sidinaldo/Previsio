using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Exportacao;

namespace Previsio.Aplicacao.Relatorios;

/// <summary>
/// As abas das planilhas do DRE e do realizado × previsto, no mesmo padrão da planilha do Dossiê.
/// </summary>
public static class PlanilhaDre
{
    public const string TextoDestaque = "Acima do limite";

    /// <summary>DRE da rede (ou do recorte): uma coluna por mês e o total do período.</summary>
    public static PlanilhaXlsx Consolidado(DreDto dre)
    {
        var colunas = new List<ColunaPlanilha>
        {
            new ColunaPlanilha("Grupo", TipoColunaPlanilha.Texto, 12),
            new ColunaPlanilha("Linha", TipoColunaPlanilha.Texto, 36)
        };
        AdicionarColunasDeMeses(colunas, dre.Meses);
        var planilha = new PlanilhaXlsx("DRE", colunas);
        AdicionarBloco(planilha, null, dre.Consolidado, dre.MostrarReceitas);
        return planilha;
    }

    /// <summary>O DRE de cada empresa, uma embaixo da outra, para filtrar no Excel.</summary>
    public static PlanilhaXlsx PorEmpresa(DreDto dre)
    {
        var colunas = new List<ColunaPlanilha>
        {
            new ColunaPlanilha("Empresa", TipoColunaPlanilha.Texto, 28),
            new ColunaPlanilha("Grupo", TipoColunaPlanilha.Texto, 12),
            new ColunaPlanilha("Linha", TipoColunaPlanilha.Texto, 36)
        };
        AdicionarColunasDeMeses(colunas, dre.Meses);
        var planilha = new PlanilhaXlsx("DRE por empresa", colunas);
        foreach (EmpresaDreDto empresa in dre.Empresas)
        {
            AdicionarBloco(planilha, empresa.Nome, empresa.Dre, dre.MostrarReceitas);
        }
        return planilha;
    }

    /// <summary>Realizado × previsto: cada mês, por categoria, e o total do período no fim.</summary>
    public static PlanilhaXlsx RealizadoPrevisto(RealizadoPrevistoDto relatorio)
    {
        var colunas = new List<ColunaPlanilha>
        {
            new ColunaPlanilha("Mês", TipoColunaPlanilha.Texto, 12),
            new ColunaPlanilha("Grupo", TipoColunaPlanilha.Texto, 10),
            new ColunaPlanilha("Categoria", TipoColunaPlanilha.Texto, 36),
            new ColunaPlanilha("Previsto", TipoColunaPlanilha.Dinheiro, 16),
            new ColunaPlanilha("Realizado", TipoColunaPlanilha.Dinheiro, 16),
            new ColunaPlanilha("Diferença", TipoColunaPlanilha.Dinheiro, 16),
            new ColunaPlanilha("Diferença (%)", TipoColunaPlanilha.Numero, 14),
            new ColunaPlanilha("Desvio > " + relatorio.LimitePercentual + "%", TipoColunaPlanilha.Texto, 16)
        };
        var planilha = new PlanilhaXlsx("Realizado x previsto", colunas);
        foreach (MesRealizadoPrevistoDto mes in relatorio.Meses)
        {
            AdicionarMes(planilha, RelatoriosFinanceirosService.NomeDoMes(mes.Mes!.Value), mes);
        }
        AdicionarMes(planilha, "Período", relatorio.Periodo);
        return planilha;
    }

    private static void AdicionarColunasDeMeses(List<ColunaPlanilha> colunas, List<DateTime> meses)
    {
        foreach (DateTime mes in meses)
        {
            colunas.Add(new ColunaPlanilha(RelatoriosFinanceirosService.NomeDoMes(mes), TipoColunaPlanilha.Dinheiro, 16));
        }
        colunas.Add(new ColunaPlanilha("Total", TipoColunaPlanilha.Dinheiro, 16));
    }

    private static void AdicionarBloco(PlanilhaXlsx planilha, string? empresa, BlocoDreDto bloco, bool mostrarReceitas)
    {
        if (mostrarReceitas)
        {
            foreach (LinhaDreDto linha in bloco.Receitas)
            {
                AdicionarLinha(planilha, empresa, "Receitas", linha);
            }
            AdicionarLinha(planilha, empresa, "Receitas", bloco.TotalReceitas);
        }
        foreach (LinhaDreDto linha in bloco.Despesas)
        {
            AdicionarLinha(planilha, empresa, "Despesas", linha);
        }
        AdicionarLinha(planilha, empresa, "Despesas", bloco.TotalDespesas);
        AdicionarLinha(planilha, empresa, "Resultado", bloco.Resultado);
    }

    private static void AdicionarLinha(PlanilhaXlsx planilha, string? empresa, string grupo, LinhaDreDto linha)
    {
        var valores = new List<object?>();
        if (empresa != null)
        {
            valores.Add(empresa);
        }
        valores.Add(grupo);
        valores.Add(linha.Nome);
        foreach (decimal valor in linha.PorMes)
        {
            valores.Add(valor);
        }
        valores.Add(linha.Total);
        planilha.AdicionarLinha(valores.ToArray());
    }

    private static void AdicionarMes(PlanilhaXlsx planilha, string mes, MesRealizadoPrevistoDto dados)
    {
        foreach (LinhaRealizadoPrevistoDto linha in dados.Saidas)
        {
            AdicionarLinhaRealizado(planilha, mes, "Saídas", linha);
        }
        AdicionarLinhaRealizado(planilha, mes, "Saídas", dados.TotalSaidas);
        if (dados.Entradas != null)
        {
            AdicionarLinhaRealizado(planilha, mes, "Entradas", dados.Entradas);
        }
    }

    private static void AdicionarLinhaRealizado(PlanilhaXlsx planilha, string mes, string grupo, LinhaRealizadoPrevistoDto linha)
    {
        string destaque = "";
        if (linha.Destaque)
        {
            destaque = TextoDestaque;
        }
        planilha.AdicionarLinha(mes, grupo, linha.Nome, linha.Previsto, linha.Realizado, linha.Diferenca, linha.Percentual, destaque);
    }
}
