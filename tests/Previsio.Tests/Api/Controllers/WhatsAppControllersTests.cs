using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Api.Controllers;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Api.Controllers;

/// <summary>
/// Rotas novas do WhatsApp: a rede de outro cliente responde 404 e o "meu WhatsApp" é sempre o do token.
/// </summary>
public class WhatsAppControllersTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly WhatsAppDeTeste _whatsapp = new WhatsAppDeTeste();
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly IConfiguration _configuracao = new ConfigurationBuilder().Build();

    private AlertasVencimentoController Alertas(ControllerContext usuario)
    {
        AlertaVencimentosService email = ServicosDeTeste.AlertaVencimentosService(
            _db, new EnvioEmailDeTeste(), _configuracao, _relogio, NullLogger<AlertaVencimentosService>.Instance, _whatsapp);
        var controller = new AlertasVencimentoController(email, ServicosDeTeste.AlertaWhatsAppService(_db, _whatsapp, _configuracao, _relogio));
        controller.ControllerContext = usuario;
        return controller;
    }

    [Fact]
    public async Task Outra_rede_nao_ve_nem_altera_nem_dispara_o_whatsapp()
    {
        var redeA = new Cliente { Nome = "A" };
        var redeB = new Cliente { Nome = "B" };
        _db.Clientes.AddRange(redeA, redeB);
        await _db.SaveChangesAsync();
        ControllerContext usuarioDeB = UsuarioDeTeste.DoCliente(redeB.Id);

        ActionResult<AlertasVencimentoDto> obter = await Alertas(usuarioDeB).Obter(redeA.Id, CancellationToken.None);
        ActionResult<AlertasVencimentoDto> alterar = await Alertas(usuarioDeB).Alterar(
            redeA.Id, new AlertasVencimentoDto { AvisoVencidasDias = 1, AlertaDiarioHora = 7, WhatsAppAtivo = true }, CancellationToken.None);
        IActionResult teste = await Alertas(usuarioDeB).EnviarTesteWhatsApp(redeA.Id, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(obter.Result);
        Assert.IsType<NotFoundObjectResult>(alterar.Result);
        Assert.IsType<NotFoundObjectResult>(teste);
        Assert.False(_db.Clientes.Single(c => c.Id == redeA.Id).WhatsAppAlertaAtivo);
        Assert.Equal(0, _whatsapp.Chamadas);
    }

    [Fact]
    public async Task Meu_whatsapp_altera_so_o_usuario_do_token()
    {
        var ana = new Usuario { Nome = "Ana", Email = "ana@a.com", SenhaHash = "x", ClienteId = 1 };
        var bia = new Usuario { Nome = "Bia", Email = "bia@a.com", SenhaHash = "x", ClienteId = 1 };
        _db.Usuarios.AddRange(ana, bia);
        await _db.SaveChangesAsync();
        var controller = new MeuWhatsAppController(ServicosDeTeste.MeuWhatsAppService(_db, _relogio));
        controller.ControllerContext = UsuarioDeTeste.Gestor(1, bia.Id);

        await controller.Alterar(new MeuWhatsAppDto { Telefone = "84999990000", OptIn = true }, CancellationToken.None);

        Assert.True(_db.Usuarios.Single(u => u.Id == bia.Id).WhatsAppOptIn);
        Assert.False(_db.Usuarios.Single(u => u.Id == ana.Id).WhatsAppOptIn);
        Assert.Null(_db.Usuarios.Single(u => u.Id == ana.Id).WhatsAppTelefone);
    }
}
