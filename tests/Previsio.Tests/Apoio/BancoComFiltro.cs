using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Comum;
using Previsio.Data;

namespace Previsio.Tests.Apoio;

/// <summary>
/// Banco em memória COM o filtro global por rede, como na API: o contexto recebe o escopo.
/// Dois contextos com o mesmo nome enxergam os mesmos dados (cada um com o seu escopo).
/// </summary>
public static class BancoComFiltro
{
    public static PrevisioDbContext Criar(EscopoDados escopo, string nome)
    {
        DbContextOptions<PrevisioDbContext> opcoes = new DbContextOptionsBuilder<PrevisioDbContext>()
            .UseInMemoryDatabase(nome)
            .Options;
        return new PrevisioDbContext(opcoes, escopo);
    }

    public static string NovoNome()
    {
        return Guid.NewGuid().ToString("N");
    }
}
