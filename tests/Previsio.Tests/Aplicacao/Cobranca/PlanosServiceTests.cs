using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Cobranca;

public class PlanosServiceTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();

    private static DadosPlanoDto Dados(string nome, decimal preco, int? cnpjs)
    {
        var dados = new DadosPlanoDto();
        dados.Nome = nome;
        dados.PrecoMensal = preco;
        dados.LimiteCnpjs = cnpjs;
        return dados;
    }

    [Fact]
    public async Task Admin_cria_e_altera_o_plano_com_limites_configuraveis()
    {
        Resultado<PlanoDto> criado = await ServicosDeTeste.Planos(_db).CriarAsync(Dados("Até 10 CNPJs", 249, 10), CancellationToken.None);
        DadosPlanoDto alteracao = Dados("Até 12 CNPJs", 279, 12);
        alteracao.LimiteUsuarios = 5;
        alteracao.LimiteAcessosClientesFinais = 30;

        Resultado<PlanoDto> alterado = await ServicosDeTeste.Planos(_db).AlterarAsync(criado.Valor!.Id, alteracao, CancellationToken.None);

        Assert.True(alterado.Sucesso);
        Plano gravado = _db.Planos.Single();
        Assert.Equal("Até 12 CNPJs", gravado.Nome);
        Assert.Equal(279, gravado.PrecoMensal);
        Assert.Equal(12, gravado.LimiteCnpjs);
        Assert.Equal(5, gravado.LimiteUsuarios);
        Assert.Equal(30, gravado.LimiteAcessosClientesFinais);
        Assert.Equal(30, alterado.Valor!.LimiteAcessosClientesFinais);
        Assert.Null(gravado.LimiteClientesFinais);
    }

    [Fact]
    public async Task Nome_repetido_e_conflito()
    {
        await ServicosDeTeste.Planos(_db).CriarAsync(Dados("Básico", 99, 3), CancellationToken.None);

        Resultado<PlanoDto> repetido = await ServicosDeTeste.Planos(_db).CriarAsync(Dados(" Básico ", 120, 5), CancellationToken.None);

        Assert.Equal(TipoResultado.Conflito, repetido.Tipo);
    }

    [Theory]
    [InlineData("", 99, 3)]
    [InlineData("Básico", -1, 3)]
    [InlineData("Básico", 99, 0)]
    public async Task Dados_invalidos_sao_recusados(string nome, decimal preco, int cnpjs)
    {
        Resultado<PlanoDto> resultado = await ServicosDeTeste.Planos(_db).CriarAsync(Dados(nome, preco, cnpjs), CancellationToken.None);

        Assert.Equal(TipoResultado.Invalido, resultado.Tipo);
        Assert.Empty(_db.Planos);
    }

    [Fact]
    public async Task Lista_conta_as_redes_de_cada_plano()
    {
        Resultado<PlanoDto> plano = await ServicosDeTeste.Planos(_db).CriarAsync(Dados("Básico", 99, 3), CancellationToken.None);
        var rede = new Cliente();
        rede.Nome = "Rede Alfa";
        rede.PlanoId = plano.Valor!.Id;
        _db.Clientes.Add(rede);
        _db.SaveChanges();

        List<PlanoDto> lista = await ServicosDeTeste.Planos(_db).ListarAsync(CancellationToken.None);

        Assert.Equal(1, lista.Single().Redes);
    }
}
