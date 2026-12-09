using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Bling;
using Previsio.Aplicacao.Comum;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Previsio.Tests.Data.Isolamento;
using Xunit;

namespace Previsio.Tests.Api.Controllers;

/// <summary>A volta do OAuth do Bling chega sem login: com o filtro global, a rota acha a empresa em modo sistema.</summary>
public class IsolamentoCallbackBlingTests
{
    [Fact]
    public async Task Callback_sem_usuario_conecta_a_empresa_da_rede_certa()
    {
        string banco = BancoComFiltro.NovoNome();
        var redes = new DuasRedes();
        EscopoDados semear = EscopoDados.SemUsuario();
        using (PrevisioDbContext db = BancoComFiltro.Criar(semear, banco))
        using (semear.UsarSistema())
        {
            redes.Gravar(db);
        }

        // O mesmo escopo: primeiro o gestor da rede B pede a URL, depois o Bling volta sem login
        ClaimsPrincipal? usuario = UsuarioDeTeste.Principal(10, Perfis.Gestor, redes.RedeB.Id);
        var escopo = new EscopoDados(() => usuario);
        using PrevisioDbContext contexto = BancoComFiltro.Criar(escopo, banco);
        var protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());
        var respostas = new RespostasFixas(_ => RespostasFixas.Json(HttpStatusCode.OK,
            "{\"access_token\":\"novo-access\",\"refresh_token\":\"novo-refresh\",\"expires_in\":21600,\"token_type\":\"Bearer\"}"));
        var fila = new FilaDeJobsDeTeste();
        BlingConexaoService conexao = ServicosDeTeste.ConexaoBling(contexto, protetor, BlingDeTeste.Criar(respostas), fila);
        Resultado<string> url = await conexao.MontarUrlConexaoAsync(redes.EmpresaB.Id, usuario, CancellationToken.None);
        string estado = Uri.UnescapeDataString(url.Valor!.Split("state=")[1].Split('&')[0]);

        usuario = null;
        var controller = new BlingController(conexao, new ConfigurationBuilder().Build(), escopo);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        IActionResult resposta = await controller.Callback("codigo", estado, CancellationToken.None);

        RedirectResult redirecionamento = Assert.IsType<RedirectResult>(resposta);
        Assert.EndsWith("bling=" + RetornoConexaoBling.Conectado, redirecionamento.Url);
        using (escopo.UsarSistema())
        {
            Empresa empresa = contexto.Empresas.Single(e => e.Id == redes.EmpresaB.Id);
            Assert.Equal("novo-refresh", protetor.Revelar(empresa.ErpRefreshTokenProtegido!));
        }
        // E a rota não deixou o escopo aberto
        Assert.Empty(contexto.Empresas.ToList());
    }
}
