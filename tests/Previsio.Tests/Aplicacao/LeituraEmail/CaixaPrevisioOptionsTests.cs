using Previsio.Aplicacao.LeituraEmail;
using Xunit;

namespace Previsio.Tests.Aplicacao.LeituraEmail;

public class CaixaPrevisioOptionsTests
{
    private static CaixaPrevisioOptions Configurada()
    {
        var opcoes = new CaixaPrevisioOptions();
        opcoes.Endereco = "notas@previsio.softioconsultoria.com.br";
        opcoes.Host = "imap.softio.com.br";
        opcoes.Usuario = "notas@previsio.softioconsultoria.com.br";
        opcoes.Senha = "senha-da-soft-io";
        return opcoes;
    }

    [Fact]
    public void Endereco_da_rede_usa_o_codigo_depois_do_mais()
    {
        Assert.Equal("notas+k7m2q9xrab@previsio.softioconsultoria.com.br", Configurada().EnderecoDaRede("k7m2q9xrab"));
    }

    [Fact]
    public void So_com_o_email_worker_a_caixa_vale_sem_leitura_imap()
    {
        var opcoes = new CaixaPrevisioOptions();
        opcoes.Endereco = "notas@previsio.softioconsultoria.com.br";
        opcoes.RecebePeloWorker = true;

        Assert.True(opcoes.Configurada);
        Assert.False(opcoes.LeImap);
        Assert.Equal("notas+k7m2q9xrab@previsio.softioconsultoria.com.br", opcoes.EnderecoDaRede("k7m2q9xrab"));
        Assert.Equal("k7m2q9xrab", opcoes.CodigoDoEndereco("notas+k7m2q9xrab@previsio.softioconsultoria.com.br"));
    }

    [Fact]
    public void Worker_sem_endereco_nao_liga_a_caixa()
    {
        var opcoes = new CaixaPrevisioOptions();
        opcoes.RecebePeloWorker = true;

        Assert.False(opcoes.Configurada);
    }

    [Fact]
    public void Sem_configuracao_nao_ha_endereco()
    {
        Assert.Null(new CaixaPrevisioOptions().EnderecoDaRede("k7m2q9xrab"));
        Assert.False(new CaixaPrevisioOptions().Configurada);
    }

    [Theory]
    [InlineData("notas+k7m2q9xrab@previsio.softioconsultoria.com.br", "k7m2q9xrab")]
    [InlineData("<NOTAS+K7M2Q9XRAB@Previsio.SoftioConsultoria.com.br>", "k7m2q9xrab")]
    [InlineData("notas@previsio.softioconsultoria.com.br", null)]
    [InlineData("notas+k7m2q9xrab@outro-dominio.com.br", null)]
    [InlineData("outra+k7m2q9xrab@previsio.softioconsultoria.com.br", null)]
    [InlineData("notas+curto@previsio.softioconsultoria.com.br", null)]
    [InlineData("notas+k7m2q9xra0@previsio.softioconsultoria.com.br", null)]
    [InlineData("", null)]
    public void Le_o_codigo_so_do_endereco_da_caixa_do_Previsio(string recebido, string? codigo)
    {
        Assert.Equal(codigo, Configurada().CodigoDoEndereco(recebido));
    }

    [Fact]
    public void Codigo_gerado_e_valido_e_muda_a_cada_vez()
    {
        var codigos = new HashSet<string>();
        for (int i = 0; i < 200; i++)
        {
            string codigo = CodigoEncaminhamento.Gerar();
            Assert.True(CodigoEncaminhamento.Valido(codigo));
            codigos.Add(codigo);
        }
        Assert.Equal(200, codigos.Count);
    }
}
