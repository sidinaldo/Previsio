using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Core.Painel.Modelos;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Data.Isolamento;

/// <summary>
/// Filtro global por rede (HasQueryFilter): para cada entidade com ClienteId ou EmpresaId, sem rede no
/// escopo não aparece nada; com a rede A, só os registros da A, mesmo pedindo pelo id ou pela empresa da B;
/// o admin vê as duas.
/// </summary>
public class FiltroGlobalRedeTests
{
    private readonly string _banco = BancoComFiltro.NovoNome();
    private readonly DuasRedes _redes = new DuasRedes();

    public FiltroGlobalRedeTests()
    {
        EscopoDados sistema = EscopoDados.SemUsuario();
        using PrevisioDbContext db = BancoComFiltro.Criar(sistema, _banco);
        using (sistema.UsarSistema())
        {
            _redes.Gravar(db);
        }
    }

    private PrevisioDbContext Contexto(EscopoDados escopo)
    {
        return BancoComFiltro.Criar(escopo, _banco);
    }

    private static EscopoDados DoUsuario(ClaimsPrincipal usuario)
    {
        return new EscopoDados(() => usuario);
    }

    private static List<int> Ids(PrevisioDbContext db, string entidade)
    {
        return DuasRedes.Consultas[entidade](db).OrderBy(id => id).ToList();
    }

    [Theory]
    [MemberData(nameof(DuasRedes.Entidades), MemberType = typeof(DuasRedes))]
    public void Sem_rede_no_escopo_nao_aparece_nada(string entidade)
    {
        using PrevisioDbContext db = Contexto(EscopoDados.SemUsuario());

        Assert.Empty(Ids(db, entidade));
    }

    [Theory]
    [MemberData(nameof(DuasRedes.Entidades), MemberType = typeof(DuasRedes))]
    public void Usuario_da_rede_A_ve_so_os_registros_da_A(string entidade)
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));

        Assert.Equal(new List<int> { _redes.DaRedeA[entidade] }, Ids(db, entidade));
    }

    [Theory]
    [MemberData(nameof(DuasRedes.Entidades), MemberType = typeof(DuasRedes))]
    public void Job_no_escopo_da_rede_B_ve_so_os_registros_da_B(string entidade)
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        using PrevisioDbContext db = Contexto(escopo);
        using (escopo.UsarRede(_redes.RedeB.Id))
        {
            Assert.Equal(new List<int> { _redes.DaRedeB[entidade] }, Ids(db, entidade));
        }
        // Fora do bloco volta a não ver nada
        Assert.Empty(Ids(db, entidade));
    }

    [Theory]
    [MemberData(nameof(DuasRedes.Entidades), MemberType = typeof(DuasRedes))]
    public void Admin_da_Soft_IO_ve_as_duas_redes(string entidade)
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.PrincipalAdmin()));

        Assert.Equal(new List<int> { _redes.DaRedeA[entidade], _redes.DaRedeB[entidade] }.OrderBy(id => id).ToList(), Ids(db, entidade));
    }

    [Theory]
    [MemberData(nameof(DuasRedes.Entidades), MemberType = typeof(DuasRedes))]
    public void Rede_A_nao_ve_o_registro_da_B_nem_pedindo_pelo_id(string entidade)
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));
        int daB = _redes.DaRedeB[entidade];

        Assert.Empty(DuasRedes.Consultas[entidade](db).Where(id => id == daB).ToList());
    }

    [Fact]
    public async Task Busca_por_id_no_repositorio_nao_devolve_o_da_outra_rede()
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));

        Assert.Null(await new Repositorio<Empresa>(db).ObterPorIdAsync(_redes.EmpresaB.Id, CancellationToken.None));
        Assert.Null(await new Repositorio<NotaFiscal>(db).ObterPorIdAsync(_redes.DaRedeB["NotaFiscal"], CancellationToken.None));
        Assert.Null(await new Repositorio<ContaPagarSincronizada>(db).ObterPorIdAsync(_redes.DaRedeB["ContaPagarSincronizada"], CancellationToken.None));
        Assert.NotNull(await new Repositorio<Empresa>(db).ObterPorIdAsync(_redes.EmpresaA.Id, CancellationToken.None));
    }

    [Fact]
    public void Com_a_EmpresaId_da_rede_B_na_rota_a_rede_A_nao_recebe_nada()
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));
        int empresaB = _redes.EmpresaB.Id;

        // O que uma rota esquecida faria: filtrar só pela empresa que veio na URL
        Assert.Empty(db.ContasPagar.Where(c => c.EmpresaId == empresaB).ToList());
        Assert.Empty(db.ContasReceber.Where(c => c.EmpresaId == empresaB).ToList());
        Assert.Empty(db.Categorias.Where(c => c.EmpresaId == empresaB).ToList());
        Assert.Empty(db.FormasPagamento.Where(f => f.EmpresaId == empresaB).ToList());
        Assert.Empty(db.FornecedoresErp.Where(f => f.EmpresaId == empresaB).ToList());
        Assert.Empty(db.NotasFiscais.Where(n => n.EmpresaId == empresaB).ToList());
        Assert.Empty(db.Avisos.Where(a => a.EmpresaId == empresaB).ToList());
        Assert.Empty(db.Empresas.Where(e => e.Id == empresaB).ToList());
    }

    [Fact]
    public void Com_o_ClienteId_da_rede_B_na_rota_a_rede_A_nao_recebe_nada()
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));
        int redeB = _redes.RedeB.Id;

        Assert.Empty(db.Clientes.Where(c => c.Id == redeB).ToList());
        Assert.Empty(db.NotasFiscais.Where(n => n.ClienteId == redeB).ToList());
        Assert.Empty(db.Usuarios.Where(u => u.ClienteId == redeB).ToList());
        Assert.Empty(db.Empresas.Where(e => e.ClienteId == redeB).ToList());
    }

    [Fact]
    public async Task Servico_chamado_sem_a_checagem_da_rota_nao_vaza_o_painel_da_outra_rede()
    {
        // Uma rota nova que esquecesse PodeAcessarCliente e passasse o ClienteId da B direto ao serviço
        EscopoDados sistema = EscopoDados.SemUsuario();
        using (PrevisioDbContext semear = Contexto(sistema))
        using (sistema.UsarSistema())
        {
            ContaPagarSincronizada conta = semear.ContasPagar.Single(c => c.EmpresaId == _redes.EmpresaB.Id);
            conta.Vencimento = RelogioBrasil.Hoje().AddDays(2);
            conta.Valor = 1500;
            conta.Situacao = 1;
            semear.SaveChanges();
        }
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));

        ResumoPainel resumo = await ServicosDeTeste.Painel(db).ResumoAsync(_redes.RedeB.Id, 30, null, CancellationToken.None);
        List<NotaDto> pendentes = await ServicosDeTeste.Notas(db, new FilaDeJobsDeTeste())
            .ListarPendentesAsync(_redes.RedeB.Id, _redes.EmpresaB.Id, null, CancellationToken.None);

        Assert.Equal(0, resumo.TotalPeriodo);
        Assert.Equal(0, resumo.QuantidadeContas);
        Assert.Empty(resumo.Empresas);
        Assert.Empty(pendentes);

        // O admin, na mesma chamada, vê a conta da B (o filtro não mudou o resultado de quem pode ver)
        using PrevisioDbContext admin = Contexto(DoUsuario(UsuarioDeTeste.PrincipalAdmin()));
        ResumoPainel daB = await ServicosDeTeste.Painel(admin).ResumoAsync(_redes.RedeB.Id, 30, null, CancellationToken.None);
        Assert.Equal(1500, daB.TotalPeriodo);
    }

    [Fact]
    public void Include_traz_so_o_que_e_da_rede()
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id)));

        List<NotaFiscal> notas = db.NotasFiscais.Include(n => n.Parcelas).Include(n => n.Empresa).ToList();

        NotaFiscal nota = Assert.Single(notas);
        Assert.Equal(_redes.EmpresaA.Id, nota.Empresa!.Id);
        Assert.Single(nota.Parcelas);
    }

    [Fact]
    public void Usuario_de_cliente_final_ve_so_a_rede_dele()
    {
        ClaimsPrincipal usuario = UsuarioDeTeste.PrincipalDoClienteFinal(_redes.RedeA.Id, _redes.DaRedeA["ClienteFinal"]);
        using PrevisioDbContext db = Contexto(DoUsuario(usuario));

        Assert.Equal(new List<int> { _redes.DaRedeA["NotaFiscal"] }, Ids(db, "NotaFiscal"));
        Assert.Equal(new List<int> { _redes.RedeA.Id }, Ids(db, "Cliente"));
    }

    [Fact]
    public void Usuario_logado_sem_rede_e_sem_ser_admin_nao_ve_nada()
    {
        using PrevisioDbContext db = Contexto(DoUsuario(UsuarioDeTeste.Principal(10, Perfis.Gestor, null)));

        Assert.Empty(Ids(db, "Cliente"));
        Assert.Empty(Ids(db, "ContaPagarSincronizada"));
    }

    [Fact]
    public void Plano_e_eventos_do_gateway_nao_pertencem_a_uma_rede_e_ficam_fora_do_filtro()
    {
        using PrevisioDbContext db = Contexto(EscopoDados.SemUsuario());

        Assert.Single(db.Planos.ToList());
    }

    [Fact]
    public void Gravar_continua_igual_com_o_filtro()
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        using PrevisioDbContext db = Contexto(escopo);
        using (escopo.UsarRede(_redes.RedeA.Id))
        {
            var regra = new RegraCategoria();
            regra.ClienteId = _redes.RedeA.Id;
            regra.CnpjFornecedor = "11222333000181";
            db.RegrasCategoria.Add(regra);
            db.SaveChanges();

            Assert.Equal(2, db.RegrasCategoria.Count());
        }
    }
}
