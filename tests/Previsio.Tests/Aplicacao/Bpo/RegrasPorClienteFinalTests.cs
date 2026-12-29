using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Categorias;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.FormasPagamento;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Core.Pagamento;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Bpo;

/// <summary>Regras e padrões de categoria e forma por cliente final: cada um só mexe e só vê os seus.</summary>
public class RegrasPorClienteFinalTests
{
    private const string Fornecedor = "12345678000199";
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private CenarioBpo _c = null!;

    private CategoriasService Categorias()
    {
        return new CategoriasService(
            new Repositorio<Cliente>(_db), new Repositorio<Empresa>(_db), new Repositorio<CategoriaFinanceira>(_db),
            new Repositorio<RegraCategoria>(_db), new Repositorio<NotaFiscal>(_db), Options.Create(new CategoriasOptions()));
    }

    private async Task Cenario()
    {
        _c = await CenarioBpo.CriarAsync(_db, RelogioBrasil.Hoje());
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = _c.A1.Id, ErpId = 1, Descricao = "Fretes", Tipo = 1 });
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = _c.B1.Id, ErpId = 2, Descricao = "Mercado", Tipo = 1 });
        _db.FormasPagamento.Add(new FormaPagamento { EmpresaId = _c.A1.Id, ErpId = 1, Descricao = "Pix", TipoPagamento = 17, Situacao = 1, Grupo = GruposFormaPagamento.Pix });
        _db.FormasPagamento.Add(new FormaPagamento { EmpresaId = _c.B1.Id, ErpId = 2, Descricao = "Boleto", TipoPagamento = 15, Situacao = 1, Grupo = GruposFormaPagamento.Boleto });
        _db.NotasFiscais.Add(new NotaFiscal { ClienteId = _c.Bpo.Id, EmpresaId = _c.B1.Id, ChaveAcesso = "F1", CnpjFornecedor = Fornecedor, NomeFornecedor = "SÓ DO BETA" });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task Categorias_do_cliente_final_ficam_separadas_das_gerais_e_das_dos_outros()
    {
        await Cenario();
        CategoriasService servico = Categorias();
        var fretes = new NovaRegraCategoriaDto { CnpjFornecedor = Fornecedor, Categoria = "Fretes" };
        await servico.AlterarPadraoAsync(_c.Bpo.Id, null, new CategoriaPadraoDto { Categoria = "Mercado" }, CancellationToken.None);
        await servico.SalvarRegraAsync(_c.Bpo.Id, null, fretes, CancellationToken.None);
        await servico.SalvarRegraAsync(_c.Bpo.Id, _c.Alfa.Id, fretes, CancellationToken.None);
        ConfiguracaoCategoriasDto alfa = (await servico.AlterarPadraoAsync(
            _c.Bpo.Id, _c.Alfa.Id, new CategoriaPadraoDto { Categoria = "fretes" }, CancellationToken.None)).Valor!;
        ConfiguracaoCategoriasDto beta = (await servico.ObterAsync(_c.Bpo.Id, _c.Beta.Id, CancellationToken.None)).Valor!;
        ConfiguracaoCategoriasDto geral = (await servico.ObterAsync(_c.Bpo.Id, null, CancellationToken.None)).Valor!;

        Assert.Equal("Fretes", alfa.CategoriaPadrao);
        Assert.Equal("Mercado", alfa.PadraoGeral);
        Assert.Equal(new[] { "Fretes" }, alfa.Opcoes.ToArray());
        Assert.DoesNotContain(alfa.Fornecedores, f => f.Cnpj == Fornecedor);
        Assert.Null(beta.CategoriaPadrao);
        Assert.Empty(beta.Regras);
        Assert.Contains(beta.Fornecedores, f => f.Cnpj == Fornecedor);
        Assert.Equal("Mercado", geral.CategoriaPadrao);
        Assert.Null(geral.PadraoGeral);
        Assert.Single(geral.Regras);

        // Remover a do cliente final não mexe na geral
        ConfiguracaoCategoriasDto semRegra = (await servico.RemoverRegraAsync(_c.Bpo.Id, alfa.Regras.Single().Id, false, CancellationToken.None)).Valor!;
        Assert.Empty(semRegra.Regras);
        Assert.Equal("Fretes", semRegra.CategoriaPadrao);
        Assert.Null(_db.RegrasCategoria.Single().ClienteFinalId);
    }

    [Fact]
    public async Task Formas_do_cliente_final_ficam_separadas_das_gerais()
    {
        await Cenario();
        FormasPagamentoService servico = ServicosDeTeste.FormasPagamentoService(_db);
        await servico.SalvarRegraAsync(_c.Bpo.Id, _c.Alfa.Id, new NovaRegraFormaPagamentoDto { CnpjFornecedor = Fornecedor, Forma = "pix" }, CancellationToken.None);
        ConfiguracaoFormasPagamentoDto alfa = (await servico.AlterarPadraoAsync(
            _c.Bpo.Id, _c.Alfa.Id, new FormaPagamentoPadraoDto { Forma = "Pix" }, CancellationToken.None)).Valor!;
        ConfiguracaoFormasPagamentoDto geral = (await servico.ObterAsync(_c.Bpo.Id, null, CancellationToken.None)).Valor!;

        Assert.Equal("Pix", alfa.FormaPadrao);
        Assert.Equal("Boleto", alfa.PadraoGeral);
        Assert.Equal("Pix", alfa.Regras.Single().Forma);
        Assert.Single(alfa.Opcoes);
        Assert.Null(geral.FormaPadrao);
        Assert.Empty(geral.Regras);
    }

    [Fact]
    public async Task Recusa_nome_que_so_existe_em_outro_cliente_final_e_cliente_final_de_fora()
    {
        await Cenario();
        CategoriasService categorias = Categorias();
        FormasPagamentoService formas = ServicosDeTeste.FormasPagamentoService(_db);
        var padrao = new CategoriaPadraoDto { Categoria = "Mercado" };
        var regra = new NovaRegraFormaPagamentoDto { CnpjFornecedor = Fornecedor, Forma = "Pix" };

        Resultado<ConfiguracaoCategoriasDto> deOutro = await categorias.AlterarPadraoAsync(_c.Bpo.Id, _c.Alfa.Id, padrao, CancellationToken.None);
        Assert.False(deOutro.Sucesso);
        Assert.Contains("deste cliente final", deOutro.Mensagem);

        // Alfa não é da rede comum; 0 ("Sem cliente final") não tem configuração própria
        Assert.False((await categorias.ObterAsync(_c.RedeComum.Id, _c.Alfa.Id, CancellationToken.None)).Sucesso);
        Assert.False((await categorias.AlterarPadraoAsync(_c.RedeComum.Id, _c.Alfa.Id, padrao, CancellationToken.None)).Sucesso);
        Assert.False((await formas.SalvarRegraAsync(_c.RedeComum.Id, _c.Alfa.Id, regra, CancellationToken.None)).Sucesso);
        Assert.False((await formas.ObterAsync(_c.Bpo.Id, 0, CancellationToken.None)).Sucesso);
        Assert.Empty(_db.RegrasFormaPagamento);
    }
}
