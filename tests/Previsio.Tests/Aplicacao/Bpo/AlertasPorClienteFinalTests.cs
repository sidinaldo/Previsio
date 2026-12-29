using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Contas;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.Sincronizacao;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Bpo;

/// <summary>
/// O que vai ao próprio cliente final do BPO: WhatsApp só para quem autorizou e só com os dados dele,
/// horários próprios (sem eles, os do BPO) e fluxo de caixa por cliente final.
/// </summary>
public class AlertasPorClienteFinalTests
{
    private const string FoneAlfa = "5584999990001";
    private const string FoneBeta = "5584999990002";
    private const string FoneGestor = "5584999990003";
    // Quarta-feira
    private static readonly DateTime Hoje = new DateTime(2026, 11, 11);
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    private readonly WhatsAppDeTeste _whatsapp = new WhatsAppDeTeste();
    private readonly IConfiguration _configuracao = new ConfigurationBuilder().Build();
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private CenarioBpo _c = null!;

    // Todos autorizaram o número; os alertas vão para os dois lados; BPO às 9h, resumo na quarta
    private async Task Cenario()
    {
        _c = await CenarioBpo.CriarAsync(_db, Hoje);
        _c.Bpo.AlertaVencimentosHora = 9;
        _c.Bpo.WhatsAppAntecedenciaDias = 3;
        _c.Bpo.ResumoSemanalDia = (int)DayOfWeek.Wednesday;
        _c.Bpo.ResumoSemanalHora = 9;
        _c.Alfa.DestinoAlertas = DestinoAlertasBpo.Ambos;
        _c.Beta.DestinoAlertas = DestinoAlertasBpo.Ambos;
        Autorizar(_c.UsuarioAlfa, FoneAlfa);
        Autorizar(_c.UsuarioBeta, FoneBeta);
        Autorizar(_c.GestorBpo, FoneGestor);
        await _db.SaveChangesAsync();
        As(9);
    }

    private static void Autorizar(Usuario usuario, string telefone)
    {
        usuario.WhatsAppTelefone = telefone;
        usuario.WhatsAppOptIn = true;
    }

    private void As(int hora, int dias = 0)
    {
        _relogio.Agora = new DateTimeOffset(2026, 11, 11 + dias, hora, 5, 0, TimeSpan.FromHours(-3));
    }

    private Task Vencimentos()
    {
        return ServicosDeTeste.AlertaVencimentosService(
            _db, _email, _configuracao, _relogio, NullLogger<AlertaVencimentosService>.Instance).EnviarDevidosAsync(CancellationToken.None);
    }

    private Task VencimentosWhatsApp()
    {
        return ServicosDeTeste.AlertaWhatsAppService(_db, _whatsapp, _configuracao, _relogio).EnviarDevidosAsync(CancellationToken.None);
    }

    private Task Resumo()
    {
        AvisosService avisos = ServicosDeTeste.AvisosService(_db, _email, _configuracao, _relogio, NullLogger<AvisosService>.Instance);
        return ServicosDeTeste.ResumoSemanalService(
            _db, avisos, _email, _configuracao, _relogio, NullLogger<ResumoSemanalService>.Instance, _whatsapp).EnviarDevidosAsync(CancellationToken.None);
    }

    private AlertasClienteFinalService Configuracao()
    {
        return new AlertasClienteFinalService(
            new Repositorio<Cliente>(_db), new Repositorio<ClienteFinal>(_db), new Repositorio<Usuario>(_db), _whatsapp);
    }

    private int EmailsDe(Usuario usuario)
    {
        return _email.Enviados.Count(m => m.Para == usuario.Email);
    }

    private static void SoAlfa(string texto)
    {
        Assert.Contains("Auto Peças Alfa", texto);
        Assert.DoesNotContain("Beta", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("9.091,01", texto);
        Assert.DoesNotContain("8.080,08", texto);
        Assert.DoesNotContain("555,55", texto);
        Assert.DoesNotContain("BPO Contábil", texto);
    }

    [Fact]
    public async Task Whatsapp_do_cliente_comeca_desligado()
    {
        await Cenario();

        await VencimentosWhatsApp();
        await Resumo();

        Assert.Empty(_whatsapp.Enviados);
    }

    [Fact]
    public async Task Whatsapp_de_vencimentos_vai_so_ao_cliente_ligado_com_os_dados_dele_e_uma_vez_por_dia()
    {
        await Cenario();
        _c.Alfa.WhatsAppAlertaAtivo = true;
        await _db.SaveChangesAsync();

        await VencimentosWhatsApp();
        await VencimentosWhatsApp();

        var mensagem = Assert.Single(_whatsapp.Enviados);
        Assert.Equal(FoneAlfa, mensagem.Telefone);
        SoAlfa(mensagem.Texto);
        Assert.Contains("303,33", mensagem.Texto);
        Assert.Contains("clienteFinalId=" + _c.Alfa.Id, mensagem.Texto);
    }

    [Theory]
    [InlineData("destino")]
    [InlineData("consentimento")]
    [InlineData("desativado")]
    [InlineData("usuario")]
    public async Task Whatsapp_nao_sai_sem_destino_consentimento_ou_cliente_ativo(string motivo)
    {
        await Cenario();
        _c.Alfa.WhatsAppAlertaAtivo = true;
        _c.Alfa.WhatsAppResumoAtivo = true;
        if (motivo == "destino")
        {
            _c.Alfa.DestinoAlertas = DestinoAlertasBpo.Bpo;
        }
        else if (motivo == "consentimento")
        {
            _c.UsuarioAlfa.WhatsAppOptIn = false;
        }
        else if (motivo == "desativado")
        {
            _c.Alfa.Ativo = false;
        }
        else
        {
            _c.UsuarioAlfa.Ativo = false;
        }
        await _db.SaveChangesAsync();

        await VencimentosWhatsApp();
        await Resumo();

        Assert.Empty(_whatsapp.Enviados);
    }

    [Fact]
    public async Task Antecedencia_propria_vale_so_para_o_cliente()
    {
        await Cenario();
        _c.Alfa.WhatsAppAlertaAtivo = true;
        _c.Alfa.WhatsAppAntecedenciaDias = 1;
        _c.Beta.WhatsAppAlertaAtivo = true;
        await _db.SaveChangesAsync();

        // As contas vencem em 3 dias: com 1 dia de antecedência, Alfa não tem o que avisar hoje
        await VencimentosWhatsApp();

        var mensagem = Assert.Single(_whatsapp.Enviados);
        Assert.Equal(FoneBeta, mensagem.Telefone);
        Assert.DoesNotContain("Alfa", mensagem.Texto);
    }

    [Fact]
    public async Task Horario_proprio_vale_para_o_cliente_e_a_equipe_segue_o_do_bpo()
    {
        await Cenario();
        _c.Bpo.WhatsAppAlertaAtivo = true;
        _c.Alfa.WhatsAppAlertaAtivo = true;
        _c.Alfa.AlertaVencimentosHora = 14;
        _c.Beta.AlertaVencimentosHora = 7;
        await _db.SaveChangesAsync();
        // 13/11: véspera do vencimento
        As(8, 2);
        await Vencimentos();
        await VencimentosWhatsApp();
        Assert.Equal(1, EmailsDe(_c.UsuarioBeta));
        Assert.Equal(0, EmailsDe(_c.UsuarioAlfa));
        Assert.Equal(0, EmailsDe(_c.GestorBpo));

        As(9, 2);
        await Vencimentos();
        await VencimentosWhatsApp();
        int daEquipe = EmailsDe(_c.GestorBpo);
        Assert.Equal(3, daEquipe);
        Assert.Equal(0, EmailsDe(_c.UsuarioAlfa));
        Assert.Equal(new[] { FoneGestor }, _whatsapp.Enviados.Select(e => e.Telefone).ToArray());

        As(14, 2);
        await Vencimentos();
        await Vencimentos();
        await VencimentosWhatsApp();
        Assert.Equal(1, EmailsDe(_c.UsuarioAlfa));
        Assert.Equal(1, EmailsDe(_c.UsuarioBeta));
        Assert.Equal(daEquipe, EmailsDe(_c.GestorBpo));
        Assert.Equal(new[] { FoneGestor, FoneAlfa }, _whatsapp.Enviados.Select(e => e.Telefone).ToArray());
    }

    [Fact]
    public async Task Whatsapp_do_cliente_nao_sai_atrasado()
    {
        await Cenario();
        _c.Alfa.WhatsAppAlertaAtivo = true;
        _c.Alfa.WhatsAppResumoAtivo = true;
        await _db.SaveChangesAsync();
        As(11);

        await VencimentosWhatsApp();
        await Resumo();

        Assert.Empty(_whatsapp.Enviados);
        // O e-mail do resumo, sim: recupera a hora perdida
        Assert.Equal(1, EmailsDe(_c.UsuarioAlfa));
    }

    [Fact]
    public async Task Resumo_no_dia_e_hora_do_cliente_por_email_e_whatsapp()
    {
        await Cenario();
        _c.Alfa.WhatsAppResumoAtivo = true;
        _c.Alfa.ResumoSemanalDia = (int)DayOfWeek.Thursday;
        _c.Alfa.ResumoSemanalHora = 16;
        await _db.SaveChangesAsync();

        await Resumo();
        Assert.Equal(0, EmailsDe(_c.UsuarioAlfa));
        Assert.Equal(1, EmailsDe(_c.UsuarioBeta));
        int daEquipe = EmailsDe(_c.GestorBpo);
        Assert.Equal(3, daEquipe);

        As(16, 1);
        await Resumo();
        await Resumo();
        Assert.Equal(1, EmailsDe(_c.UsuarioAlfa));
        Assert.Equal(1, EmailsDe(_c.UsuarioBeta));
        Assert.Equal(daEquipe, EmailsDe(_c.GestorBpo));
        var mensagem = Assert.Single(_whatsapp.Enviados);
        Assert.Equal(FoneAlfa, mensagem.Telefone);
        SoAlfa(mensagem.Texto);
    }

    [Fact]
    public async Task Resumo_do_bpo_desligado_nao_manda_email_mas_o_whatsapp_do_cliente_sai()
    {
        await Cenario();
        _c.Bpo.ResumoSemanalAtivo = false;
        _c.Alfa.WhatsAppResumoAtivo = true;
        await _db.SaveChangesAsync();

        await Resumo();

        Assert.Empty(_email.Enviados);
        Assert.Equal(FoneAlfa, Assert.Single(_whatsapp.Enviados).Telefone);
    }

    [Fact]
    public async Task Configuracao_guarda_volta_ao_bpo_e_recusa_valores_invalidos()
    {
        await Cenario();
        int bpo = _c.Bpo.Id;
        int alfa = _c.Alfa.Id;
        var dados = new AlteracaoAlertasClienteFinalDto
        {
            WhatsAppAlertaAtivo = true, AlertaHora = 14, WhatsAppAntecedenciaDias = 7, ResumoDia = 7, ResumoHora = 8, MostrarFluxoCaixa = false
        };

        AlertasClienteFinalDto salvo = (await Configuracao().AlterarAsync(bpo, alfa, dados, CancellationToken.None)).Valor!;
        AlertasClienteFinalDto padrao = (await Configuracao().AlterarAsync(bpo, alfa, new AlteracaoAlertasClienteFinalDto(), CancellationToken.None)).Valor!;

        Assert.Equal(14, salvo.AlertaHora);
        Assert.Equal(9, salvo.BpoAlertaHora);
        Assert.False(salvo.MostrarFluxoCaixa);
        Assert.Equal(1, salvo.WhatsAppDestinatarios);
        Assert.Equal("Ambos", salvo.DestinoAlertas);
        Assert.Null(padrao.AlertaHora);
        Assert.Null(padrao.MostrarFluxoCaixa);
        foreach (var ruim in new[]
        {
            new AlteracaoAlertasClienteFinalDto { AlertaHora = 24 }, new AlteracaoAlertasClienteFinalDto { ResumoHora = -1 },
            new AlteracaoAlertasClienteFinalDto { WhatsAppAntecedenciaDias = 2 }, new AlteracaoAlertasClienteFinalDto { ResumoDia = 8 }
        })
        {
            Assert.Equal(TipoResultado.Invalido, (await Configuracao().AlterarAsync(bpo, alfa, ruim, CancellationToken.None)).Tipo);
        }
        Assert.Equal(TipoResultado.Invalido, (await Configuracao().ObterAsync(_c.RedeComum.Id, alfa, CancellationToken.None)).Tipo);
        Assert.Equal(TipoResultado.NaoEncontrado, (await Configuracao().ObterAsync(bpo, 9999, CancellationToken.None)).Tipo);
    }

    [Fact]
    public async Task Fluxo_de_caixa_segue_o_bpo_ou_a_escolha_do_cliente()
    {
        await Cenario();
        // O painel usa o dia de verdade
        ContaReceberSincronizada deAlfa = await _db.ContasReceber.FirstAsync(c => c.EmpresaId == _c.A1.Id);
        ContaReceberSincronizada deBeta = await _db.ContasReceber.FirstAsync(c => c.EmpresaId == _c.B1.Id);
        deAlfa.Vencimento = RelogioBrasil.Hoje().AddDays(2);
        deBeta.Vencimento = RelogioBrasil.Hoje().AddDays(2);
        _c.Bpo.MostrarFluxoCaixa = false;
        _c.Alfa.MostrarFluxoCaixa = true;
        await _db.SaveChangesAsync();
        var painel = ServicosDeTeste.Painel(_db);
        var receber = ServicosDeTeste.ContasReceberService(_db, TimeProvider.System, Options.Create(new SincronizacaoOptions()));

        var alfa = await painel.ResumoAsync(_c.Bpo.Id, 30, _c.Alfa.Id, CancellationToken.None);
        var beta = await painel.ResumoAsync(_c.Bpo.Id, 30, _c.Beta.Id, CancellationToken.None);
        var todos = await painel.ResumoAsync(_c.Bpo.Id, 30, null, CancellationToken.None);
        PaginaContasReceberDto listaBeta = (await receber.ListarAsync(
            _c.Bpo.Id, new FiltroContasReceber { ClienteFinalId = _c.Beta.Id }, 1, CancellationToken.None)).Valor!;
        FluxoCaixaDasEmpresas fluxo = await FluxoCaixaDasEmpresas.DaRedeAsync(_db.Clientes, _c.Bpo.Id, CancellationToken.None);

        Assert.True(alfa.FluxoCaixaAtivo);
        Assert.Equal(11.11m, alfa.TotalEntradasPeriodo);
        Assert.False(beta.FluxoCaixaAtivo);
        Assert.Equal(11.11m, todos.TotalEntradasPeriodo);
        Assert.False(listaBeta.FluxoCaixaAtivo);
        Assert.Equal(new[] { _c.A1.Id, _c.A2.Id }, fluxo.Empresas(_db.Empresas.Where(e => e.ClienteId == _c.Bpo.Id)).OrderBy(id => id).ToArray());
    }
}
