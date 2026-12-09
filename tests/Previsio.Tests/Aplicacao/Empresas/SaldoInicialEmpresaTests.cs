using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Mapeamentos;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Core.Painel;
using Previsio.Core.Painel.Modelos;
using Previsio.Data;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Empresas;

/// <summary>
/// Saldo inicial por empresa: quem altera, validação e isolamento entre empresas e redes.
/// </summary>
public class SaldoInicialEmpresaTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());

    private async Task<Empresa> CadastrarEmpresa(string rede, string nome, bool ativa = true)
    {
        Cliente? cliente = _db.Clientes.FirstOrDefault(c => c.Nome == rede);
        if (cliente == null)
        {
            cliente = new Cliente { Nome = rede };
            _db.Clientes.Add(cliente);
            await _db.SaveChangesAsync();
        }
        var empresa = new Empresa { ClienteId = cliente.Id, Nome = nome, Cnpj = "1122233300018" + (_db.Empresas.Count() + 1), Ativo = ativa };
        _db.Empresas.Add(empresa);
        await _db.SaveChangesAsync();
        return empresa;
    }

    private EmpresasService Servico()
    {
        return ServicosDeTeste.Empresas(_db, _protetor);
    }

    private static ClaimsPrincipal Gestor(int clienteId)
    {
        return UsuarioDeTeste.Principal(5, Perfis.Gestor, clienteId);
    }

    private static SaldoInicialDto Saldo(decimal? valor, DateTime? data)
    {
        return new SaldoInicialDto { Valor = valor, Data = data };
    }

    // ---------------------------------------------------------------- quem pode alterar

    private static async Task<bool> Autorizado(string metodo, ClaimsPrincipal usuario)
    {
        var servicos = new ServiceCollection();
        servicos.AddLogging();
        servicos.AddAuthorization();
        ServiceProvider provedor = servicos.BuildServiceProvider();

        MethodInfo acao = typeof(EmpresasController).GetMethod(metodo)!;
        List<IAuthorizeData> regras = acao.GetCustomAttributes<AuthorizeAttribute>().Cast<IAuthorizeData>().ToList();
        Assert.NotEmpty(regras);
        AuthorizationPolicy? politica = await AuthorizationPolicy.CombineAsync(
            provedor.GetRequiredService<IAuthorizationPolicyProvider>(), regras);
        AuthorizationResult resultado = await provedor.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(usuario, null, politica!);
        return resultado.Succeeded;
    }

    [Theory]
    [InlineData(nameof(EmpresasController.AlterarSaldoInicial))]
    [InlineData(nameof(EmpresasController.RemoverSaldoInicial))]
    public async Task So_Admin_e_Gestor_alteram_o_Cliente_so_ve(string metodo)
    {
        Assert.False(await Autorizado(metodo, UsuarioDeTeste.Principal(2, Perfis.Cliente, 1)));
        Assert.True(await Autorizado(metodo, UsuarioDeTeste.Principal(3, Perfis.Gestor, 1)));
        Assert.True(await Autorizado(metodo, UsuarioDeTeste.PrincipalAdmin()));
    }

    [Fact]
    public void A_tela_sabe_quem_pode_alterar_pelo_usuario_da_API()
    {
        Assert.False(UsuarioMapeamento.ParaDto(new Usuario { Perfil = PerfilUsuario.Cliente }).PodeAlterarSaldoInicial);
        Assert.True(UsuarioMapeamento.ParaDto(new Usuario { Perfil = PerfilUsuario.Gestor }).PodeAlterarSaldoInicial);
        Assert.True(UsuarioMapeamento.ParaDto(new Usuario { Perfil = PerfilUsuario.Admin }).PodeAlterarSaldoInicial);
    }

    // ---------------------------------------------------------------- informar e alterar

    [Fact]
    public async Task Gestor_informa_saldo_negativo_e_sem_data_fica_hoje()
    {
        Empresa loja = await CadastrarEmpresa("Rede A", "Centro");

        Resultado<EmpresaDto> resposta = await Servico().AlterarSaldoInicialAsync(
            loja.Id, Saldo(-1234.567m, null), Gestor(loja.ClienteId), CancellationToken.None);

        Assert.Equal(TipoResultado.Sucesso, resposta.Tipo);
        Assert.Equal(-1234.57m, resposta.Valor!.SaldoInicial);
        Assert.Equal(RelogioBrasil.Hoje(), resposta.Valor.SaldoInicialData);
        Assert.True(resposta.Valor.SaldoInicialInformado);
        Empresa salva = _db.Empresas.Single(e => e.Id == loja.Id);
        Assert.Equal(-1234.57m, salva.SaldoInicial);
    }

    [Fact]
    public async Task Alterar_troca_valor_e_data()
    {
        Empresa loja = await CadastrarEmpresa("Rede A", "Centro");
        DateTime ontem = RelogioBrasil.Hoje().AddDays(-1);
        await Servico().AlterarSaldoInicialAsync(loja.Id, Saldo(100m, null), Gestor(loja.ClienteId), CancellationToken.None);

        Resultado<EmpresaDto> resposta = await Servico().AlterarSaldoInicialAsync(
            loja.Id, Saldo(10000m, ontem), Gestor(loja.ClienteId), CancellationToken.None);

        Assert.Equal(10000m, resposta.Valor!.SaldoInicial);
        Assert.Equal(ontem, resposta.Valor.SaldoInicialData);
    }

    [Fact]
    public async Task Recusa_sem_valor_com_data_futura_ou_fora_do_limite()
    {
        Empresa loja = await CadastrarEmpresa("Rede A", "Centro");
        EmpresasService servico = Servico();

        Resultado<EmpresaDto> semValor = await servico.AlterarSaldoInicialAsync(loja.Id, Saldo(null, null), Gestor(loja.ClienteId), CancellationToken.None);
        Resultado<EmpresaDto> futura = await servico.AlterarSaldoInicialAsync(
            loja.Id, Saldo(10m, RelogioBrasil.Hoje().AddDays(1)), Gestor(loja.ClienteId), CancellationToken.None);
        Resultado<EmpresaDto> grande = await servico.AlterarSaldoInicialAsync(
            loja.Id, Saldo(EmpresasService.SaldoInicialMaximo + 1m, null), Gestor(loja.ClienteId), CancellationToken.None);

        Assert.Equal(TipoResultado.Invalido, semValor.Tipo);
        Assert.Equal(EmpresasService.MensagemSaldoObrigatorio, semValor.Mensagem);
        Assert.Equal(TipoResultado.Invalido, futura.Tipo);
        Assert.Equal(EmpresasService.MensagemSaldoDataFutura, futura.Mensagem);
        Assert.Equal(TipoResultado.Invalido, grande.Tipo);
        Assert.Null(_db.Empresas.Single(e => e.Id == loja.Id).SaldoInicial);
    }

    [Fact]
    public async Task Remover_volta_para_nao_informado()
    {
        Empresa loja = await CadastrarEmpresa("Rede A", "Centro");
        await Servico().AlterarSaldoInicialAsync(loja.Id, Saldo(500m, null), Gestor(loja.ClienteId), CancellationToken.None);

        Resultado<EmpresaDto> resposta = await Servico().RemoverSaldoInicialAsync(loja.Id, Gestor(loja.ClienteId), CancellationToken.None);

        Assert.False(resposta.Valor!.SaldoInicialInformado);
        Assert.Null(resposta.Valor.SaldoInicial);
        Assert.Null(resposta.Valor.SaldoInicialData);
    }

    // ---------------------------------------------------------------- isolamento

    [Fact]
    public async Task Gestor_de_outra_rede_nao_ve_nem_altera()
    {
        Empresa daRedeA = await CadastrarEmpresa("Rede A", "Centro");
        Empresa daRedeB = await CadastrarEmpresa("Rede B", "Shopping");

        Resultado<EmpresaDto> alterar = await Servico().AlterarSaldoInicialAsync(
            daRedeA.Id, Saldo(999m, null), Gestor(daRedeB.ClienteId), CancellationToken.None);
        Resultado<EmpresaDto> remover = await Servico().RemoverSaldoInicialAsync(
            daRedeA.Id, Gestor(daRedeB.ClienteId), CancellationToken.None);
        Resultado<EmpresaDto> inexistente = await Servico().AlterarSaldoInicialAsync(
            9999, Saldo(1m, null), UsuarioDeTeste.PrincipalAdmin(), CancellationToken.None);

        Assert.Equal(TipoResultado.NaoEncontrado, alterar.Tipo);
        Assert.Equal(TipoResultado.NaoEncontrado, remover.Tipo);
        Assert.Equal(TipoResultado.NaoEncontrado, inexistente.Tipo);
        Assert.Null(_db.Empresas.Single(e => e.Id == daRedeA.Id).SaldoInicial);
    }

    [Fact]
    public async Task Alterar_uma_empresa_nao_mexe_na_outra_da_mesma_rede()
    {
        Empresa centro = await CadastrarEmpresa("Rede A", "Centro");
        Empresa bairro = await CadastrarEmpresa("Rede A", "Bairro");

        await Servico().AlterarSaldoInicialAsync(centro.Id, Saldo(10000m, null), Gestor(centro.ClienteId), CancellationToken.None);

        Assert.Null(_db.Empresas.Single(e => e.Id == bairro.Id).SaldoInicial);
    }

    [Fact]
    public async Task Painel_soma_so_as_empresas_ativas_da_propria_rede()
    {
        Empresa centro = await CadastrarEmpresa("Rede A", "Centro");
        Empresa antiga = await CadastrarEmpresa("Rede A", "Antiga", ativa: false);
        Empresa outraRede = await CadastrarEmpresa("Rede B", "Shopping");
        centro.SaldoInicial = 10000m;
        centro.SaldoInicialData = RelogioBrasil.Hoje();
        antiga.SaldoInicial = 70000m;
        antiga.SaldoInicialData = RelogioBrasil.Hoje();
        outraRede.SaldoInicial = 50000m;
        outraRede.SaldoInicialData = RelogioBrasil.Hoje();
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = centro.Id, ErpId = 1, Vencimento = RelogioBrasil.Hoje().AddDays(1), Valor = 12000m, Situacao = SituacaoConta.EmAberto
        });
        await _db.SaveChangesAsync();

        ResumoPainel redeA = await ServicosDeTeste.Painel(_db).ResumoAsync(centro.ClienteId, 30, CancellationToken.None);
        ResumoPainel redeB = await ServicosDeTeste.Painel(_db).ResumoAsync(outraRede.ClienteId, 30, CancellationToken.None);

        Assert.Equal(10000m, redeA.SaldoInicial);
        Assert.Equal(-2000m, redeA.Semanas[0].SaldoAcumulado);
        Assert.Equal(-2000m, redeA.Empresas.Single().SaldoAcumulado);
        Assert.Equal(50000m, redeB.SaldoInicial);
        Assert.Equal(50000m, redeB.Semanas[0].SaldoAcumulado);
        Assert.DoesNotContain(redeB.Empresas, e => e.EmpresaId == centro.Id);
    }

    [Fact]
    public async Task Dossie_mostra_o_saldo_de_cada_empresa_e_o_aviso_da_que_nao_informou()
    {
        Empresa centro = await CadastrarEmpresa("Rede A", "Centro");
        Empresa bairro = await CadastrarEmpresa("Rede A", "Bairro");
        centro.SaldoInicial = 10000m;
        centro.SaldoInicialData = RelogioBrasil.Hoje();
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = centro.Id, ErpId = 1, Vencimento = RelogioBrasil.Hoje().AddDays(1), Valor = 12000m, Situacao = SituacaoConta.EmAberto
        });
        await _db.SaveChangesAsync();

        Resultado<DossieDto> dossie = await ServicosDeTeste.Dossie(_db).MontarAsync(centro.ClienteId, 30, null, null, CancellationToken.None);

        Assert.Equal(TipoResultado.Sucesso, dossie.Tipo);
        ProjecaoCaixaDto projecao = dossie.Valor!.Projecao;
        Assert.Equal(10000m, projecao.SaldoInicial);
        Assert.Equal(-2000m, projecao.Semanas[0].SaldoAcumulado);
        Assert.Equal("1 empresa sem saldo inicial informado — entra como zero na projeção", projecao.AvisoSaldoInicial);
        EmpresaDossieDto empresaCentro = dossie.Valor.Empresas.Single(e => e.Nome == "Centro");
        EmpresaDossieDto empresaBairro = dossie.Valor.Empresas.Single(e => e.Nome == "Bairro");
        Assert.Equal(-2000m, empresaCentro.SaldoAcumulado);
        Assert.Equal(SaldoInicialProjecao.AvisoNaoInformado, empresaBairro.AvisoSaldoInicial);
        Assert.Null(empresaBairro.SaldoInicial);
    }
}
