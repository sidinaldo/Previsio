using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Resumos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.WhatsApp;

/// <summary>
/// O resumo semanal também por WhatsApp: mesmo texto do e-mail, liga/desliga próprio, só na hora
/// marcada, e o e-mail segue igual quando o WhatsApp falha.
/// </summary>
public class ResumoWhatsAppTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    private readonly WhatsAppDeTeste _whatsapp = new WhatsAppDeTeste();
    // Segunda-feira, 16/11/2026, 10h em Brasília
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste { Agora = new DateTimeOffset(2026, 11, 16, 13, 0, 0, TimeSpan.Zero) };
    private Cliente _rede = null!;

    private ResumoSemanalService Servico()
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { { "Front:Url", "https://app.previsio.com.br/#" } })
            .Build();
        var avisos = ServicosDeTeste.AvisosService(_db, _email, configuracao, _relogio, NullLogger<AvisosService>.Instance);
        return ServicosDeTeste.ResumoSemanalService(_db, avisos, _email, configuracao, _relogio, NullLogger<ResumoSemanalService>.Instance, _whatsapp);
    }

    private async Task CadastrarRede(bool emailAtivo, bool whatsAppAtivo)
    {
        _rede = new Cliente
        {
            Nome = "Rede Auto Center", ResumoSemanalAtivo = emailAtivo, WhatsAppResumoAtivo = whatsAppAtivo,
            ResumoSemanalDia = (int)DayOfWeek.Monday, ResumoSemanalHora = 10
        };
        _db.Clientes.Add(_rede);
        await _db.SaveChangesAsync();
        _db.Usuarios.Add(new Usuario
        {
            Nome = "Ana", Email = "ana@rede.com", SenhaHash = "x", ClienteId = _rede.Id, WhatsAppTelefone = "5584999990000", WhatsAppOptIn = true
        });
        _db.Usuarios.Add(new Usuario { Nome = "Bruno", Email = "bruno@rede.com", SenhaHash = "x", ClienteId = _rede.Id });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task Com_os_dois_ligados_manda_o_mesmo_resumo_por_email_e_por_whatsapp()
    {
        await CadastrarRede(emailAtivo: true, whatsAppAtivo: true);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(2, _email.Enviados.Count);
        var mensagem = Assert.Single(_whatsapp.Enviados);
        string textoDoEmail = _email.Enviados.Single(e => e.Para == "ana@rede.com").Texto.TrimEnd();
        Assert.Equal("*Previsio*" + textoDoEmail.Substring("Previsio".Length), mensagem.Texto);
        Assert.Equal(TipoEnvioWhatsApp.ResumoSemanal, _db.EnviosWhatsApp.Single().Tipo);
    }

    [Fact]
    public async Task So_o_whatsapp_ligado_nao_manda_email()
    {
        await CadastrarRede(emailAtivo: false, whatsAppAtivo: true);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Empty(_email.Enviados);
        Assert.Single(_whatsapp.Enviados);
    }

    [Fact]
    public async Task Whatsapp_desligado_continua_so_com_email()
    {
        await CadastrarRede(emailAtivo: true, whatsAppAtivo: false);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(2, _email.Enviados.Count);
        Assert.Equal(0, _whatsapp.Chamadas);
    }

    [Fact]
    public async Task Falha_no_whatsapp_nao_muda_o_email_nem_a_marca_do_envio()
    {
        await CadastrarRede(emailAtivo: true, whatsAppAtivo: true);
        _whatsapp.Falhar = true;

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(2, _email.Enviados.Count);
        Assert.Equal(SituacaoEnvioWhatsApp.Falha, _db.EnviosWhatsApp.Single().Situacao);
        Assert.Equal(_relogio.Agora.UtcDateTime, _db.Clientes.Single(c => c.Id == _rede.Id).ResumoSemanalEnviadoEm);
    }

    [Fact]
    public async Task Atrasado_o_email_sai_mas_o_whatsapp_nao_sai_fora_da_hora()
    {
        await CadastrarRede(emailAtivo: true, whatsAppAtivo: true);
        // O servidor ficou fora às 10h e o job rodou às 11h
        _relogio.Agora = _relogio.Agora.AddHours(1);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(2, _email.Enviados.Count);
        Assert.Empty(_whatsapp.Enviados);
    }

    [Fact]
    public async Task Configuracao_liga_o_whatsapp_do_resumo_e_a_tela_antiga_nao_desliga()
    {
        await CadastrarRede(emailAtivo: true, whatsAppAtivo: false);

        Resultado<ResumoSemanalDto> ligado = await Servico().AlterarAsync(
            _rede.Id, new AlteracaoResumoSemanalDto { Ativo = true, Dia = 1, Hora = 10, WhatsAppAtivo = true }, CancellationToken.None);
        Resultado<ResumoSemanalDto> semCampo = await Servico().AlterarAsync(
            _rede.Id, new AlteracaoResumoSemanalDto { Ativo = true, Dia = 2, Hora = 10 }, CancellationToken.None);

        Assert.True(ligado.Valor!.WhatsAppAtivo);
        Assert.True(ligado.Valor.WhatsAppDisponivel);
        Assert.Equal(1, ligado.Valor.WhatsAppDestinatarios);
        Assert.True(semCampo.Valor!.WhatsAppAtivo);
        Assert.Equal(2, semCampo.Valor.Dia);
    }
}
