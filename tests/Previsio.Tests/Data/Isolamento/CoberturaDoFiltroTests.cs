using Microsoft.EntityFrameworkCore.Metadata;
using Previsio.Aplicacao.Comum;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Data.Isolamento;

/// <summary>
/// Trava para o futuro: toda entidade do banco que pertence a uma rede (tem ClienteId ou EmpresaId, ou é
/// parcela de nota) precisa ter o filtro global. Uma tabela nova sem filtro quebra este teste.
/// </summary>
public class CoberturaDoFiltroTests
{
    // Sem dono: o catálogo de planos, o registro dos eventos do gateway, a caixa do Previsio e as
    // configurações do SaaS
    private static readonly string[] ForaDoFiltro = { "Plano", "EventoGateway", "CaixaPrevisio", "ConfiguracaoSaas" };

    [Fact]
    public void Toda_entidade_de_rede_tem_filtro_global()
    {
        using PrevisioDbContext db = BancoComFiltro.Criar(EscopoDados.SemUsuario(), BancoComFiltro.NovoNome());
        var semFiltro = new List<string>();
        var comFiltro = new List<string>();
        foreach (IEntityType entidade in db.Model.GetEntityTypes())
        {
            string nome = entidade.ClrType.Name;
            bool temFiltro = entidade.GetQueryFilter() != null;
            if (temFiltro)
            {
                comFiltro.Add(nome);
                continue;
            }
            if (!ForaDoFiltro.Contains(nome))
            {
                semFiltro.Add(nome);
            }
        }

        Assert.Empty(semFiltro);
        Assert.Equal(20, comFiltro.Count);
    }

    [Fact]
    public void As_entidades_fora_do_filtro_nao_pertencem_a_uma_rede()
    {
        using PrevisioDbContext db = BancoComFiltro.Criar(EscopoDados.SemUsuario(), BancoComFiltro.NovoNome());
        foreach (string nome in ForaDoFiltro)
        {
            IEntityType entidade = db.Model.GetEntityTypes().Single(e => e.ClrType.Name == nome);
            Assert.Null(entidade.FindProperty("ClienteId"));
            Assert.Null(entidade.FindProperty("EmpresaId"));
        }
    }
}
