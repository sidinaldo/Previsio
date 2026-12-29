using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Previsio.Api.Autenticacao;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Bpo;

/// <summary>
/// Modo BPO fora das telas de consulta: cadastro de clientes finais, vínculo dos CNPJs, usuários,
/// avisos, alerta de vencimentos e resumo por cliente final, contador da cobrança e o token.
/// </summary>
public class ModoBpoTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    // 11/11/2026, 09h em Brasília
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    private readonly IConfiguration _configuracao = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { { "Front:Url", "https://app.previsio.com.br/#" } })
        .Build();
    private CenarioBpo _c = null!;

    private static readonly DateTime Hoje = new DateTime(2026, 11, 11);

    private async Task Cenario()
    {
        _c = await CenarioBpo.CriarAsync(_db, Hoje);
    }

    private ClientesFinaisService ClientesFinais()
    {
        return ServicosDeTeste.ClientesFinais(_db);
    }

    private AvisosService Avisos()
    {
        return ServicosDeTeste.AvisosService(_db, _email, _configuracao, _relogio, NullLogger<AvisosService>.Instance);
    }

    private AlertaVencimentosService Alerta()
    {
        return ServicosDeTeste.AlertaVencimentosService(_db, _email, _configuracao, _relogio, NullLogger<AlertaVencimentosService>.Instance);
    }

    private ResumoSemanalService Resumo()
    {
        return ServicosDeTeste.ResumoSemanalService(_db, Avisos(), _email, _configuracao, _relogio, NullLogger<ResumoSemanalService>.Instance);
    }

    private List<MensagemEmail> EmailsPara(Usuario usuario)
    {
        return _email.Enviados.Where(m => m.Para == usuario.Email).ToList();
    }

    private static void SoDeAlfa(MensagemEmail mensagem)
    {
        string texto = mensagem.Assunto + mensagem.Html + mensagem.Texto;
        Assert.Contains("Auto Peças Alfa", texto);
        Assert.DoesNotContain("Beta", texto);
        Assert.DoesNotContain("BETA", texto);
        Assert.DoesNotContain("9.091,01", texto);
        Assert.DoesNotContain("8.080,08", texto);
        Assert.DoesNotContain("Escritório BPO", texto);
    }

    // Escopo

    [Fact]
    public async Task Escopo_do_usuario_de_cliente_final_e_sempre_o_dele()
    {
        await Cenario();
        EscopoClienteFinalService escopo = ServicosDeTeste.EscopoClienteFinal(_db);
        ClaimsPrincipal alfa = UsuarioDeTeste.PrincipalDoClienteFinal(_c.Bpo.Id, _c.Alfa.Id);

        Resultado<int?> semPedido = await escopo.ResolverAsync(alfa, _c.Bpo.Id, null, CancellationToken.None);
        Resultado<int?> oProprio = await escopo.ResolverAsync(alfa, _c.Bpo.Id, _c.Alfa.Id, CancellationToken.None);
        Resultado<int?> outro = await escopo.ResolverAsync(alfa, _c.Bpo.Id, _c.Beta.Id, CancellationToken.None);
        Resultado<int?> semVinculo = await escopo.ResolverAsync(alfa, _c.Bpo.Id, 0, CancellationToken.None);

        Assert.Equal(_c.Alfa.Id, semPedido.Valor);
        Assert.Equal(_c.Alfa.Id, oProprio.Valor);
        Assert.Equal(TipoResultado.Proibido, outro.Tipo);
        Assert.Equal(TipoResultado.Proibido, semVinculo.Tipo);
        Assert.True(await escopo.EmpresaNoEscopoAsync(alfa, _c.A2.Id, CancellationToken.None));
        Assert.False(await escopo.EmpresaNoEscopoAsync(alfa, _c.B1.Id, CancellationToken.None));
        Assert.False(await escopo.EmpresaNoEscopoAsync(alfa, _c.SemVinculo.Id, CancellationToken.None));
    }

    [Fact]
    public async Task Usuario_do_bpo_e_da_rede_comum_seguem_sem_filtro()
    {
        await Cenario();
        EscopoClienteFinalService escopo = ServicosDeTeste.EscopoClienteFinal(_db);
        ClaimsPrincipal doBpo = UsuarioDeTeste.Principal(_c.UsuarioBpo.Id, Perfis.Cliente, _c.Bpo.Id);
        ClaimsPrincipal daRede = UsuarioDeTeste.Principal(_c.UsuarioRedeComum.Id, Perfis.Cliente, _c.RedeComum.Id);

        Assert.Null((await escopo.ResolverAsync(doBpo, _c.Bpo.Id, null, CancellationToken.None)).Valor);
        Assert.Equal(_c.Beta.Id, (await escopo.ResolverAsync(doBpo, _c.Bpo.Id, _c.Beta.Id, CancellationToken.None)).Valor);
        Assert.Null((await escopo.ResolverAsync(daRede, _c.RedeComum.Id, null, CancellationToken.None)).Valor);
        Assert.Equal(TipoResultado.NaoEncontrado, (await escopo.ResolverAsync(daRede, _c.RedeComum.Id, 0, CancellationToken.None)).Tipo);
        Assert.True(await escopo.EmpresaNoEscopoAsync(doBpo, _c.B1.Id, CancellationToken.None));
    }

    // Rotas

    [Fact]
    public void Usuario_de_cliente_final_so_chama_as_rotas_de_consulta_marcadas()
    {
        var permitidas = new List<string>();
        foreach (Type controller in typeof(BloqueioClienteFinalFiltro).Assembly.GetTypes()
            .Where(t => typeof(Microsoft.AspNetCore.Mvc.ControllerBase).IsAssignableFrom(t) && !t.IsAbstract))
        {
            foreach (var metodo in controller.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
            {
                bool rota = metodo.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute), true).Length > 0;
                if (!rota)
                {
                    continue;
                }
                var descritor = new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor
                {
                    MethodInfo = metodo, ControllerTypeInfo = controller.GetTypeInfo2()
                };
                if (BloqueioClienteFinalFiltro.Permite(descritor))
                {
                    permitidas.Add(controller.Name.Replace("Controller", "") + "." + metodo.Name);
                }
            }
        }

        var esperadas = new[]
        {
            "Autenticacao.EsqueciSenha", "Autenticacao.Eu", "Autenticacao.Login", "Autenticacao.RedefinirSenha", "Autenticacao.TrocarSenha",
            "Avisos.Listar", "Avisos.MarcarVistos",
            "Clientes.ListarEmpresas", "Clientes.Obter",
            "ContasPagar.Listar", "ContasReceber.Listar", "ContasReceber.ObterFluxoCaixa",
            "Exportacao.ContasPagar", "Exportacao.ContasReceber", "Exportacao.Notas",
            "MeuWhatsApp.Alterar", "MeuWhatsApp.Obter",
            "Notas.Listar", "Notas.NotasPendentes", "Notas.TotalPendentes",
            "Painel.Resumo", "Painel.Vencimentos",
            "Relatorios.Dre", "Relatorios.Exportar", "Relatorios.ExportarDre", "Relatorios.ExportarRealizadoPrevisto",
            "Relatorios.Obter", "Relatorios.RealizadoPrevisto"
        };
        Assert.Equal(esperadas.OrderBy(n => n).ToArray(), permitidas.OrderBy(n => n).ToArray());
    }

    // Clientes finais

    [Fact]
    public async Task Cliente_final_so_existe_em_rede_bpo_e_o_nome_nao_repete()
    {
        await Cenario();

        Resultado<ClienteFinalDto> naRedeComum = await ClientesFinais().CriarAsync(_c.RedeComum.Id, new NovoClienteFinalDto { Nome = "X" }, CancellationToken.None);
        Resultado<ClienteFinalDto> repetido = await ClientesFinais().CriarAsync(_c.Bpo.Id, new NovoClienteFinalDto { Nome = "Mercado Beta" }, CancellationToken.None);
        Resultado<ClienteFinalDto> destinoRuim = await ClientesFinais().CriarAsync(_c.Bpo.Id, new NovoClienteFinalDto { Nome = "Gama", DestinoAlertas = "Todos" }, CancellationToken.None);
        Resultado<ClienteFinalDto> novo = await ClientesFinais().CriarAsync(_c.Bpo.Id, new NovoClienteFinalDto { Nome = "Gama", DestinoAlertas = "Ambos" }, CancellationToken.None);
        Resultado<List<ClienteFinalDto>> lista = await ClientesFinais().ListarAsync(_c.Bpo.Id, CancellationToken.None);

        Assert.Equal(TipoResultado.Invalido, naRedeComum.Tipo);
        Assert.Equal(TipoResultado.Conflito, repetido.Tipo);
        Assert.Equal(TipoResultado.Invalido, destinoRuim.Tipo);
        Assert.Equal("Ambos", novo.Valor!.DestinoAlertas);
        Assert.Equal(new[] { "Auto Peças Alfa", "Gama", "Mercado Beta" }, lista.Valor!.Select(f => f.Nome).ToArray());
        ClienteFinalDto alfa = lista.Valor![0];
        Assert.Equal(2, alfa.QuantidadeEmpresas);
        Assert.Equal(1, alfa.QuantidadeUsuarios);
    }

    [Fact]
    public async Task Vincular_empresa_so_a_cliente_final_ativo_da_mesma_rede()
    {
        await Cenario();
        var deOutroBpo = new Cliente { Nome = "Outro BPO", EhBpo = true };
        _db.Clientes.Add(deOutroBpo);
        await _db.SaveChangesAsync();
        var alheio = new ClienteFinal { ClienteId = deOutroBpo.Id, Nome = "Alheio" };
        _db.ClientesFinais.Add(alheio);
        await _db.SaveChangesAsync();

        Resultado<EmpresaDto> paraOutroBpo = await ClientesFinais().VincularEmpresaAsync(_c.SemVinculo.Id, alheio.Id, CancellationToken.None);
        Resultado<EmpresaDto> naRedeComum = await ClientesFinais().VincularEmpresaAsync(_c.Loja1.Id, _c.Alfa.Id, CancellationToken.None);
        Resultado<EmpresaDto> paraAlfa = await ClientesFinais().VincularEmpresaAsync(_c.SemVinculo.Id, _c.Alfa.Id, CancellationToken.None);
        Resultado<EmpresaDto> deVolta = await ClientesFinais().VincularEmpresaAsync(_c.A2.Id, null, CancellationToken.None);

        Assert.Equal(TipoResultado.NaoEncontrado, paraOutroBpo.Tipo);
        Assert.Equal(TipoResultado.Invalido, naRedeComum.Tipo);
        Assert.Equal(_c.Alfa.Id, paraAlfa.Valor!.ClienteFinalId);
        Assert.Null(deVolta.Valor!.ClienteFinalId);
        Assert.Null(_db.Empresas.Find(_c.Loja1.Id)!.ClienteFinalId);
    }

    [Fact]
    public async Task Contador_da_cobranca_conta_clientes_finais_e_cnpjs_ativos()
    {
        await Cenario();
        await ClientesFinais().CriarAsync(_c.Bpo.Id, new NovoClienteFinalDto { Nome = "Gama" }, CancellationToken.None);
        await ClientesFinais().AlterarAsync(_c.Bpo.Id, _c.Beta.Id, new AlteracaoClienteFinalDto { Ativo = false }, CancellationToken.None);

        Resultado<UsoBpoDto> uso = await ClientesFinais().UsoAsync(_c.Bpo.Id, CancellationToken.None);
        Resultado<UsoBpoDto> redeComum = await ClientesFinais().UsoAsync(_c.RedeComum.Id, CancellationToken.None);

        Assert.Equal(2, uso.Valor!.ClientesFinaisAtivos);
        Assert.Equal(2, uso.Valor.CnpjsDeClientesFinais);
        Assert.Equal(1, uso.Valor.CnpjsSemClienteFinal);
        Assert.Equal(5, uso.Valor.CnpjsAtivos);
        Assert.Equal(TipoResultado.Invalido, redeComum.Tipo);
    }

    [Fact]
    public async Task Nao_desliga_o_bpo_com_cliente_final_ativo()
    {
        await Cenario();
        var clientes = ServicosDeTeste.Clientes(_db, null!);

        Resultado<ClienteDto> comAtivos = await clientes.AlterarAsync(_c.Bpo.Id, new AlteracaoClienteDto { EhBpo = false }, CancellationToken.None);
        await ClientesFinais().AlterarAsync(_c.Bpo.Id, _c.Alfa.Id, new AlteracaoClienteFinalDto { Ativo = false }, CancellationToken.None);
        await ClientesFinais().AlterarAsync(_c.Bpo.Id, _c.Beta.Id, new AlteracaoClienteFinalDto { Ativo = false }, CancellationToken.None);
        Resultado<ClienteDto> semAtivos = await clientes.AlterarAsync(_c.Bpo.Id, new AlteracaoClienteDto { EhBpo = false }, CancellationToken.None);
        Resultado<ClienteDto> ligaOutra = await clientes.AlterarAsync(_c.RedeComum.Id, new AlteracaoClienteDto { EhBpo = true }, CancellationToken.None);

        Assert.Equal(TipoResultado.Invalido, comAtivos.Tipo);
        Assert.False(semAtivos.Valor!.EhBpo);
        Assert.True(ligaOutra.Valor!.EhBpo);
    }

    // Usuários

    [Fact]
    public async Task Gestor_do_bpo_cria_usuario_de_cliente_final_so_com_perfil_cliente_e_da_propria_rede()
    {
        await Cenario();
        ClaimsPrincipal gestor = UsuarioDeTeste.Principal(_c.GestorBpo.Id, Perfis.Gestor, _c.Bpo.Id);
        ClaimsPrincipal gestorRede = UsuarioDeTeste.Principal(99, Perfis.Gestor, _c.RedeComum.Id);

        Resultado<UsuarioDto> ok = await ServicosDeTeste.Usuarios(_db).CriarAsync(gestor,
            new NovoUsuarioDto { Nome = "Novo Alfa", Email = "novo@alfa.com", Senha = "Senha@12345", ClienteFinalId = _c.Alfa.Id }, CancellationToken.None);
        Resultado<UsuarioDto> gestorDeCliente = await ServicosDeTeste.Usuarios(_db).CriarAsync(gestor,
            new NovoUsuarioDto { Nome = "G", Email = "g@alfa.com", Senha = "Senha@12345", Perfil = "Gestor", ClienteFinalId = _c.Alfa.Id }, CancellationToken.None);
        Resultado<UsuarioDto> deOutraRede = await ServicosDeTeste.Usuarios(_db).CriarAsync(gestorRede,
            new NovoUsuarioDto { Nome = "Intruso", Email = "i@rede.com", Senha = "Senha@12345", ClienteFinalId = _c.Alfa.Id }, CancellationToken.None);

        Assert.Equal(_c.Alfa.Id, ok.Valor!.ClienteFinalId);
        Assert.Equal("Auto Peças Alfa", ok.Valor.ClienteFinalNome);
        Assert.True(ok.Valor.SomenteConsulta);
        Assert.Equal(TipoResultado.Invalido, gestorDeCliente.Tipo);
        Assert.Equal(TipoResultado.Invalido, deOutraRede.Tipo);
    }

    [Fact]
    public async Task Trocar_o_cliente_final_do_usuario_derruba_as_sessoes()
    {
        await Cenario();
        ClaimsPrincipal gestor = UsuarioDeTeste.Principal(_c.GestorBpo.Id, Perfis.Gestor, _c.Bpo.Id);
        string carimbo = _c.UsuarioAlfa.CarimboSeguranca;

        Resultado<UsuarioDto> paraBeta = await ServicosDeTeste.Usuarios(_db).AlterarAsync(
            gestor, _c.UsuarioAlfa.Id, new AlteracaoUsuarioDto { ClienteFinalId = _c.Beta.Id }, CancellationToken.None);

        Assert.Equal(_c.Beta.Id, paraBeta.Valor!.ClienteFinalId);
        Assert.Equal("Mercado Beta", paraBeta.Valor.ClienteFinalNome);
        Assert.NotEqual(carimbo, _db.Usuarios.Find(_c.UsuarioAlfa.Id)!.CarimboSeguranca);

        Resultado<UsuarioDto> doBpo = await ServicosDeTeste.Usuarios(_db).AlterarAsync(
            gestor, _c.UsuarioAlfa.Id, new AlteracaoUsuarioDto { ClienteFinalId = 0 }, CancellationToken.None);
        Assert.Null(doBpo.Valor!.ClienteFinalId);
    }

    [Fact]
    public async Task Cliente_final_desativado_nao_entra_mais()
    {
        await Cenario();
        AutenticacaoService autenticacao = ServicosDeTeste.Autenticacao(_db);
        Usuario alfa = _db.Usuarios.Find(_c.UsuarioAlfa.Id)!;
        autenticacao.DefinirSenha(alfa, "Senha@12345");
        await _db.SaveChangesAsync();

        Usuario? antes = await autenticacao.AutenticarAsync("ana@alfa.com", "Senha@12345", CancellationToken.None);
        await ClientesFinais().AlterarAsync(_c.Bpo.Id, _c.Alfa.Id, new AlteracaoClienteFinalDto { Ativo = false }, CancellationToken.None);
        Usuario? depois = await autenticacao.AutenticarAsync("ana@alfa.com", "Senha@12345", CancellationToken.None);

        Assert.NotNull(antes);
        Assert.Null(depois);
    }

    [Fact]
    public async Task Token_do_usuario_de_cliente_final_leva_o_cliente_final()
    {
        await Cenario();
        var opcoes = new JwtOptions { Chave = new string('k', 48), Emissor = "previsio", Audiencia = "previsio", ValidadeMinutos = 60 };
        var gerador = new GeradorTokenJwt(Options.Create(opcoes));

        string token = gerador.Gerar(_c.UsuarioAlfa).Token;
        string tokenBpo = gerador.Gerar(_c.UsuarioBpo).Token;

        var leitor = new JsonWebTokenHandler();
        JsonWebToken lido = leitor.ReadJsonWebToken(token);
        Assert.Equal(_c.Alfa.Id.ToString(), lido.GetClaim(ClaimsPrevisio.ClienteFinalId).Value);
        Assert.False(leitor.ReadJsonWebToken(tokenBpo).TryGetClaim(ClaimsPrevisio.ClienteFinalId, out _));
    }

    [Fact]
    public async Task Login_conta_se_a_rede_e_bpo_e_o_nome_do_cliente_final()
    {
        await Cenario();
        AutenticacaoService autenticacao = ServicosDeTeste.Autenticacao(_db);
        var alfa = new UsuarioDto();
        var rede = new UsuarioDto();

        await autenticacao.PreencherBpoAsync(_c.UsuarioAlfa, alfa, CancellationToken.None);
        await autenticacao.PreencherBpoAsync(_c.UsuarioRedeComum, rede, CancellationToken.None);

        Assert.True(alfa.RedeBpo);
        Assert.Equal("Auto Peças Alfa", alfa.ClienteFinalNome);
        Assert.False(rede.RedeBpo);
        Assert.Null(rede.ClienteFinalNome);
    }

    // Avisos

    [Fact]
    public async Task Sininho_do_usuario_de_cliente_final_so_tem_avisos_das_empresas_dele_e_ele_nao_recebe_o_email_de_avisos()
    {
        await Cenario();
        AvisosService avisos = Avisos();
        await avisos.AtualizarAsync(_c.Bpo.Id, CancellationToken.None);

        PainelAvisosDto? alfa = await avisos.PainelAsync(_c.UsuarioAlfa.Id, CancellationToken.None);
        PainelAvisosDto? bpo = await avisos.PainelAsync(_c.UsuarioBpo.Id, CancellationToken.None);
        await avisos.EnviarNovosAsync(CancellationToken.None);

        Assert.NotEmpty(alfa!.Itens);
        Assert.All(alfa.Itens, a => Assert.True(a.EmpresaId == _c.A1.Id || a.EmpresaId == _c.A2.Id));
        Assert.Contains(bpo!.Itens, a => a.EmpresaId == _c.B1.Id);
        Assert.Empty(EmailsPara(_c.UsuarioAlfa));
        Assert.NotEmpty(EmailsPara(_c.UsuarioBpo));
    }

    // Alerta de vencimentos

    private void Em9h()
    {
        _relogio.Agora = new DateTimeOffset(2026, 11, 11, 12, 5, 0, TimeSpan.Zero);
    }

    private async Task PrepararAlerta()
    {
        await Cenario();
        // Contas que vencem amanhã em todas as empresas, para cada cliente final ter o que avisar
        int erp = 1000;
        foreach (Empresa empresa in new[] { _c.A1, _c.B1, _c.SemVinculo, _c.Loja1 })
        {
            string fornecedor = empresa.ClienteFinalId == _c.Alfa.Id ? CenarioBpo.FornecedorAlfa : "OUTRO";
            if (empresa.ClienteFinalId == _c.Beta.Id)
            {
                fornecedor = CenarioBpo.FornecedorBeta;
            }
            _db.ContasPagar.Add(new ContaPagarSincronizada
            {
                EmpresaId = empresa.Id, ErpId = erp++, Vencimento = Hoje.AddDays(1), Valor = 10m + erp,
                Situacao = SituacaoConta.EmAberto, FornecedorNome = fornecedor
            });
        }
        foreach (Cliente rede in new[] { _c.Bpo, _c.RedeComum })
        {
            rede.AlertaVencimentosHora = 9;
        }
        await _db.SaveChangesAsync();
        Em9h();
    }

    [Fact]
    public async Task Alerta_com_destino_bpo_vai_so_para_o_bpo_um_email_por_cliente_final()
    {
        await PrepararAlerta();

        await Alerta().EnviarDevidosAsync(CancellationToken.None);

        List<MensagemEmail> doBpo = EmailsPara(_c.UsuarioBpo);
        Assert.Equal(3, doBpo.Count);
        SoDeAlfa(doBpo.Single(m => m.Assunto.EndsWith("Auto Peças Alfa")));
        Assert.Contains("clienteFinalId=" + _c.Alfa.Id, doBpo.Single(m => m.Assunto.EndsWith("Auto Peças Alfa")).Html);
        Assert.Single(doBpo, m => m.Assunto.EndsWith("Mercado Beta"));
        Assert.Single(doBpo, m => m.Assunto.EndsWith("BPO Contábil"));
        Assert.Empty(EmailsPara(_c.UsuarioAlfa));
        Assert.Empty(EmailsPara(_c.UsuarioBeta));
    }

    [Fact]
    public async Task Alerta_com_destino_cliente_final_vai_so_para_ele_e_so_com_os_dados_dele()
    {
        await PrepararAlerta();
        _c.Alfa.DestinoAlertas = DestinoAlertasBpo.ClienteFinal;
        _c.Beta.DestinoAlertas = DestinoAlertasBpo.Ambos;
        await _db.SaveChangesAsync();

        await Alerta().EnviarDevidosAsync(CancellationToken.None);

        MensagemEmail paraAlfa = Assert.Single(EmailsPara(_c.UsuarioAlfa));
        SoDeAlfa(paraAlfa);
        MensagemEmail paraBeta = Assert.Single(EmailsPara(_c.UsuarioBeta));
        Assert.DoesNotContain("Alfa", paraBeta.Html);
        List<MensagemEmail> doBpo = EmailsPara(_c.UsuarioBpo);
        Assert.DoesNotContain(doBpo, m => m.Assunto.EndsWith("Auto Peças Alfa"));
        Assert.Single(doBpo, m => m.Assunto.EndsWith("Mercado Beta"));
    }

    [Fact]
    public async Task Alerta_da_rede_comum_continua_um_email_so_com_as_lojas()
    {
        await PrepararAlerta();

        await Alerta().EnviarDevidosAsync(CancellationToken.None);

        MensagemEmail email = Assert.Single(EmailsPara(_c.UsuarioRedeComum));
        Assert.EndsWith("Rede Comum", email.Assunto);
        Assert.DoesNotContain("clienteFinalId", email.Html);
    }

    // Resumo semanal

    [Fact]
    public async Task Resumo_do_cliente_final_so_tem_os_dados_dele()
    {
        await Cenario();
        _c.Alfa.DestinoAlertas = DestinoAlertasBpo.Ambos;
        foreach (Cliente rede in new[] { _c.Bpo, _c.RedeComum })
        {
            rede.ResumoSemanalDia = (int)DayOfWeek.Wednesday;
            rede.ResumoSemanalHora = 9;
        }
        await _db.SaveChangesAsync();
        // Quarta, 11/11/2026, 09h05 em Brasília
        Em9h();

        await Resumo().EnviarDevidosAsync(CancellationToken.None);

        MensagemEmail paraAlfa = Assert.Single(EmailsPara(_c.UsuarioAlfa));
        SoDeAlfa(paraAlfa);
        Assert.Empty(EmailsPara(_c.UsuarioBeta));
        List<MensagemEmail> doBpo = EmailsPara(_c.UsuarioBpo);
        Assert.Equal(3, doBpo.Count);
        Assert.Single(EmailsPara(_c.UsuarioRedeComum));
    }
}

internal static class TipoInfo
{
    public static System.Reflection.TypeInfo GetTypeInfo2(this Type tipo)
    {
        return System.Reflection.IntrospectionExtensions.GetTypeInfo(tipo);
    }
}
