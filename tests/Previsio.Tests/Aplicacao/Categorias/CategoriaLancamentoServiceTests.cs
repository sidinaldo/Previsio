using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Categorias;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Categorias;

public class CategoriaLancamentoServiceTests
{
    private const long Contato = 555;
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private Cliente _rede = null!;
    private Empresa _empresa = null!;
    private NotaFiscal _nota = null!;

    private CategoriaLancamentoService CriarServico(CategoriasOptions? opcoes = null)
    {
        // As categorias já estão guardadas (de hoje): não busca no Bling
        var bling = BlingDeTeste.Criar(new RespostasFixas(_ => RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}")));
        return new CategoriaLancamentoService(
            new Repositorio<RegraCategoria>(_db),
            new Repositorio<Cliente>(_db),
            new Repositorio<ContaPagarSincronizada>(_db),
            new Repositorio<CategoriaFinanceira>(_db),
            new CategoriasBlingService(new Repositorio<CategoriaFinanceira>(_db), bling, NullLogger<CategoriasBlingService>.Instance),
            Options.Create(opcoes ?? new CategoriasOptions()));
    }

    private async Task Cadastrar(string? categoriaPadrao)
    {
        _rede = new Cliente { Nome = "Rede", CategoriaPadrao = categoriaPadrao };
        _db.Clientes.Add(_rede);
        await _db.SaveChangesAsync();
        _empresa = new Empresa { ClienteId = _rede.Id, Nome = "Loja", Cnpj = "11222333000181" };
        _db.Empresas.Add(_empresa);
        await _db.SaveChangesAsync();
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = _empresa.Id, ErpId = 11, Descricao = "Fretes", Tipo = 1 });
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = _empresa.Id, ErpId = 12, Descricao = "Compras de mercadorias", Tipo = 1 });
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = _empresa.Id, ErpId = 20, Descricao = "Peças", Tipo = 2 });
        _nota = new NotaFiscal { ClienteId = _rede.Id, EmpresaId = _empresa.Id, CnpjFornecedor = "12.345.678/0001-99", NomeFornecedor = "ROTA SUL" };
        await _db.SaveChangesAsync();
    }

    private Task<long?> Escolher(CategoriasOptions? opcoes = null)
    {
        return CriarServico(opcoes).EscolherAsync(_nota, _empresa, Contato, "conta", "token", CancellationToken.None);
    }

    [Fact]
    public async Task Regra_da_rede_acha_a_categoria_pelo_nome_sem_ligar_para_acento_e_maiusculas()
    {
        await Cadastrar(null);
        _db.RegrasCategoria.Add(new RegraCategoria { ClienteId = _rede.Id, CnpjFornecedor = "12345678000199", Categoria = "  FRÉTES " });
        await _db.SaveChangesAsync();

        Assert.Equal(11, await Escolher());
    }

    [Fact]
    public async Task Regra_com_categoria_que_a_empresa_nao_tem_segue_para_o_proximo_passo()
    {
        await Cadastrar("Compras de mercadorias");
        // "Peças" existe, mas é de receita
        _db.RegrasCategoria.Add(new RegraCategoria { ClienteId = _rede.Id, CnpjFornecedor = "12345678000199", Categoria = "Peças" });
        await _db.SaveChangesAsync();

        Assert.Equal(12, await Escolher());
    }

    [Fact]
    public async Task Sem_regra_aprende_com_a_ultima_conta_do_fornecedor_no_Bling()
    {
        await Cadastrar("Compras de mercadorias");
        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = _empresa.Id, ErpId = 1, ErpContatoId = Contato, CategoriaErpId = 12, CategoriaConferidaEm = DateTime.UtcNow.AddDays(-5) });
        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = _empresa.Id, ErpId = 2, ErpContatoId = Contato, CategoriaErpId = 11, CategoriaConferidaEm = DateTime.UtcNow.AddDays(-1) });
        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = _empresa.Id, ErpId = 3, ErpContatoId = 999, CategoriaErpId = 12, CategoriaConferidaEm = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        Assert.Equal(11, await Escolher());
    }

    [Fact]
    public async Task Sem_regra_nem_historico_usa_a_categoria_padrao_da_rede()
    {
        await Cadastrar("compras de MERCADORIAS");

        Assert.Equal(12, await Escolher());
    }

    [Fact]
    public async Task Rede_sem_padrao_usa_a_categoria_automatica()
    {
        // Padrão automático: "Compras de Mercadorias" (a empresa tem "Compras de mercadorias")
        await Cadastrar(null);

        Assert.Equal(12, await Escolher());
    }

    [Fact]
    public async Task Com_a_automatica_desligada_e_sem_padrao_lanca_sem_categoria()
    {
        await Cadastrar(null);

        Assert.Null(await Escolher(new CategoriasOptions { PadraoAutomatico = "" }));
    }

    private async Task<ClienteFinal> ClienteFinalDaEmpresa(string? padrao)
    {
        _rede.EhBpo = true;
        var clienteFinal = new ClienteFinal { ClienteId = _rede.Id, Nome = "Alfa", CategoriaPadrao = padrao };
        _db.ClientesFinais.Add(clienteFinal);
        await _db.SaveChangesAsync();
        _empresa.ClienteFinalId = clienteFinal.Id;
        await _db.SaveChangesAsync();
        return clienteFinal;
    }

    private void Regra(int? clienteFinalId, string nome)
    {
        _db.RegrasCategoria.Add(new RegraCategoria { ClienteId = _rede.Id, ClienteFinalId = clienteFinalId, CnpjFornecedor = "12345678000199", Categoria = nome });
    }

    [Fact]
    public async Task Regra_do_cliente_final_vem_antes_da_geral_e_a_de_outro_nao_vale()
    {
        await Cadastrar(null);
        ClienteFinal alfa = await ClienteFinalDaEmpresa(null);
        var beta = new ClienteFinal { ClienteId = _rede.Id, Nome = "Beta" };
        _db.ClientesFinais.Add(beta);
        await _db.SaveChangesAsync();
        Regra(null, "Compras de mercadorias");
        Regra(beta.Id, "Fretes");
        await _db.SaveChangesAsync();
        Assert.Equal(12, await Escolher());

        Regra(alfa.Id, "Fretes");
        await _db.SaveChangesAsync();
        Assert.Equal(11, await Escolher());
    }

    [Fact]
    public async Task Regra_do_cliente_final_que_a_empresa_nao_tem_usa_a_geral()
    {
        await Cadastrar(null);
        ClienteFinal alfa = await ClienteFinalDaEmpresa(null);
        Regra(alfa.Id, "Não existe");
        Regra(null, "Fretes");
        await _db.SaveChangesAsync();

        Assert.Equal(11, await Escolher());
    }

    [Fact]
    public async Task Padrao_do_cliente_final_vem_antes_do_padrao_da_rede_e_depois_do_historico()
    {
        await Cadastrar("Compras de mercadorias");
        await ClienteFinalDaEmpresa("Fretes");
        Assert.Equal(11, await Escolher());

        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = _empresa.Id, ErpId = 70, ErpContatoId = Contato, CategoriaErpId = 12, CategoriaConferidaEm = DateTime.UtcNow });
        await _db.SaveChangesAsync();
        Assert.Equal(12, await Escolher());
    }

    [Fact]
    public async Task Padrao_do_cliente_final_que_a_empresa_nao_tem_usa_o_da_rede()
    {
        await Cadastrar("Compras de mercadorias");
        await ClienteFinalDaEmpresa("Não existe");

        Assert.Equal(12, await Escolher());
    }
}
