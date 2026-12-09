using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Api.Autenticacao;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Usuarios;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Previsio.Tests.Data.Isolamento;
using Xunit;

namespace Previsio.Tests.Api.Controllers;

/// <summary>
/// Com o filtro global e sem usuário na requisição, as rotas sem login continuam funcionando porque
/// declaram o modo sistema: login, webhook do Asaas. E o e-mail continua único em todas as redes.
/// </summary>
public class IsolamentoRotasSemLoginTests
{
    private readonly string _banco = BancoComFiltro.NovoNome();
    private readonly DuasRedes _redes = new DuasRedes();

    public IsolamentoRotasSemLoginTests()
    {
        EscopoDados sistema = EscopoDados.SemUsuario();
        using PrevisioDbContext db = BancoComFiltro.Criar(sistema, _banco);
        using (sistema.UsarSistema())
        {
            _redes.Gravar(db);
            Usuario gestorB = db.Usuarios.Single(u => u.ClienteId == _redes.RedeB.Id);
            gestorB.SenhaHash = new HashSenhaIdentity().Gerar(gestorB, "Senha@12345");
            db.SaveChanges();
        }
    }

    private static ControllerContext Anonimo()
    {
        var contexto = new ControllerContext();
        contexto.HttpContext = new DefaultHttpContext();
        return contexto;
    }

    [Fact]
    public async Task Login_sem_usuario_na_requisicao_acha_o_usuario_de_qualquer_rede()
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        using PrevisioDbContext db = BancoComFiltro.Criar(escopo, _banco);
        IConfiguration configuracao = new ConfigurationBuilder().Build();
        AutenticacaoService autenticacao = ServicosDeTeste.Autenticacao(db);
        var jwt = new JwtOptions();
        jwt.Chave = "chave-de-teste-com-mais-de-32-caracteres-123456";
        var controller = new AutenticacaoController(
            autenticacao,
            ServicosDeTeste.RedefinicaoSenhaService(db, autenticacao, new EnvioEmailDeTeste(), configuracao, new AmbienteAplicacao(false),
                TimeProvider.System, NullLogger<RedefinicaoSenhaService>.Instance),
            new GeradorTokenJwt(Options.Create(jwt)),
            escopo);
        controller.ControllerContext = Anonimo();
        var dados = new LoginDto();
        dados.Email = "gestor" + _redes.RedeB.Id + "@rede.com";
        dados.Senha = "Senha@12345";

        ActionResult<RespostaLoginDto> resposta = await controller.Login(dados, CancellationToken.None);

        Assert.NotNull(resposta.Value);
        Assert.Equal(_redes.RedeB.Id, resposta.Value!.Usuario.ClienteId);
        // Depois da rota, o escopo volta a não ver nada
        Assert.Empty(db.Usuarios.ToList());
    }

    [Fact]
    public async Task Webhook_do_Asaas_sem_usuario_acha_a_assinatura_da_rede()
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        using PrevisioDbContext db = BancoComFiltro.Criar(escopo, _banco);
        var gateway = new GatewayCobrancaDeTeste();
        var controller = new CobrancaController(
            ServicosDeTeste.Cobranca(db, gateway, new RelogioDeTeste()), gateway, NullLogger<CobrancaController>.Instance, escopo);
        var http = new DefaultHttpContext();
        byte[] corpo = Encoding.UTF8.GetBytes("{\"id\":\"evt_1\",\"event\":\"PAYMENT_RECEIVED\",\"payment\":{\"id\":\"pay_novo\",\"subscription\":\"sub_"
            + _redes.RedeB.Id + "\",\"value\":99,\"dueDate\":\"2026-11-11\",\"paymentDate\":\"2026-11-11\"}}");
        http.Request.Body = new MemoryStream(corpo);
        http.Request.ContentLength = corpo.Length;
        http.Request.Headers["asaas-access-token"] = gateway.Token;
        var contexto = new ControllerContext();
        contexto.HttpContext = http;
        controller.ControllerContext = contexto;

        IActionResult resposta = await controller.WebhookAsaas(CancellationToken.None);

        Assert.IsType<OkResult>(resposta);
        using (escopo.UsarSistema())
        {
            Assert.Equal(SituacaoContrato.Contratado, db.Clientes.Single(c => c.Id == _redes.RedeB.Id).Contrato);
            Assert.Equal(SituacaoAssinatura.Ativa, db.Assinaturas.Single(a => a.ClienteId == _redes.RedeB.Id).Situacao);
        }
    }

    [Fact]
    public async Task Email_de_usuario_de_outra_rede_continua_em_uso_para_o_gestor_da_rede_A()
    {
        var escopo = new EscopoDados(() => UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id));
        using PrevisioDbContext db = BancoComFiltro.Criar(escopo, _banco);
        var usuarios = new UsuariosService(
            new Previsio.Data.Repositorios.Repositorio<Usuario>(db),
            new Previsio.Data.Repositorios.Repositorio<Cliente>(db),
            ServicosDeTeste.Autenticacao(db),
            escopo);
        var dados = new NovoUsuarioDto();
        dados.Nome = "Copia";
        dados.Email = "gestor" + _redes.RedeB.Id + "@rede.com";
        dados.Senha = "senha-boa-123";
        dados.Perfil = "Cliente";
        dados.ClienteId = _redes.RedeA.Id;

        Resultado<UsuarioDto> resultado = await usuarios.CriarAsync(UsuarioDeTeste.Principal(10, Perfis.Gestor, _redes.RedeA.Id), dados, CancellationToken.None);

        Assert.Equal(TipoResultado.Conflito, resultado.Tipo);
        Assert.Equal("Já existe um usuário com esse e-mail.", resultado.Mensagem);
    }
}
