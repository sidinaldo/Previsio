using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Saude;
using Previsio.Aplicacao.WhatsApp;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.WhatsApp;

/// <summary>
/// Quando o WhatsApp falha com todos os destinatários do dia (número bloqueado), abre um aviso
/// no sininho e a rede aparece na tela Saúde. Fecha sozinho quando um dia seguinte entrega.
/// </summary>
public class WhatsAppFalhandoTests
{
    private class AgendaVazia : IAgendaJobs
    {
        public List<ExecucaoAgendada> Agendados()
        {
            return new List<ExecucaoAgendada>();
        }
    }

    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    // 11/11/2026, 09h em Brasília
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    private static readonly DateTime Hoje = new DateTime(2026, 11, 11);
    private Cliente _rede = null!;
    private int _usuario = 1;

    private AvisosService Avisos()
    {
        IConfiguration configuracao = new ConfigurationBuilder().Build();
        return ServicosDeTeste.AvisosService(_db, _email, configuracao, _relogio, NullLogger<AvisosService>.Instance);
    }

    private SaudeService Saude()
    {
        return ServicosDeTeste.SaudeService(_db, Avisos(), new AgendaVazia(), _relogio);
    }

    private async Task CadastrarRede(bool alerta = true, bool resumo = false)
    {
        _rede = new Cliente { Nome = "Rede Auto Center", WhatsAppAlertaAtivo = alerta, WhatsAppResumoAtivo = resumo };
        _db.Clientes.Add(_rede);
        await _db.SaveChangesAsync();
    }

    private void Envio(DateTime dia, SituacaoEnvioWhatsApp situacao, string? erro = null, int? clienteId = null)
    {
        _db.EnviosWhatsApp.Add(new EnvioWhatsApp
        {
            ClienteId = clienteId ?? _rede.Id, UsuarioId = _usuario++, Tipo = TipoEnvioWhatsApp.Vencimentos, Dia = dia,
            Situacao = situacao, Tentativas = 1, Erro = erro, UltimaTentativaEm = dia.AddHours(12)
        });
    }

    private async Task<List<Aviso>> AvisosAbertosDeWhatsApp()
    {
        return await _db.Avisos.Where(a => a.Tipo == TipoAviso.WhatsAppFalhando && a.ResolvidoEm == null).ToListAsync();
    }

    [Fact]
    public async Task Falha_com_todos_os_destinatarios_do_dia_abre_aviso_que_lembra_do_email()
    {
        await CadastrarRede();
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número sem WhatsApp");
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Evolution não respondeu");
        await _db.SaveChangesAsync();

        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Aviso aviso = Assert.Single(await AvisosAbertosDeWhatsApp());
        Assert.Equal(_rede.Id, aviso.ClienteId);
        Assert.Equal("WhatsApp sem entregar os alertas", aviso.Titulo);
        Assert.Contains("11/11/2026", aviso.Mensagem);
        Assert.Contains("2 mensagens com falha", aviso.Mensagem);
        Assert.Contains("continuam indo por e-mail", aviso.Mensagem);
        Assert.Equal("/pages/configuracoes", aviso.Link);
        Assert.Null(aviso.EmpresaId);
    }

    [Fact]
    public async Task Uma_entrega_no_dia_nao_abre_aviso()
    {
        await CadastrarRede();
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número sem WhatsApp");
        Envio(Hoje, SituacaoEnvioWhatsApp.Enviado);
        await _db.SaveChangesAsync();

        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Assert.Empty(await AvisosAbertosDeWhatsApp());
    }

    [Fact]
    public async Task Rede_com_whatsapp_desligado_nao_abre_aviso_mesmo_com_falhas_antigas()
    {
        await CadastrarRede(alerta: false, resumo: false);
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número bloqueado");
        await _db.SaveChangesAsync();

        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Assert.Empty(await AvisosAbertosDeWhatsApp());
    }

    [Fact]
    public async Task So_o_resumo_ligado_tambem_vale()
    {
        await CadastrarRede(alerta: false, resumo: true);
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número bloqueado");
        await _db.SaveChangesAsync();

        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Assert.Single(await AvisosAbertosDeWhatsApp());
    }

    [Fact]
    public async Task Entrega_no_dia_seguinte_fecha_o_aviso_sozinho()
    {
        await CadastrarRede();
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número bloqueado");
        await _db.SaveChangesAsync();
        await Avisos().AtualizarAsync(null, CancellationToken.None);
        Assert.Single(await AvisosAbertosDeWhatsApp());

        // Trocou o número; no dia seguinte a mensagem sai
        _relogio.Agora = _relogio.Agora.AddDays(1);
        Envio(Hoje.AddDays(1), SituacaoEnvioWhatsApp.Enviado);
        await _db.SaveChangesAsync();
        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Assert.Empty(await AvisosAbertosDeWhatsApp());
    }

    [Fact]
    public async Task Desligar_o_whatsapp_fecha_o_aviso()
    {
        await CadastrarRede();
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número bloqueado");
        await _db.SaveChangesAsync();
        await Avisos().AtualizarAsync(null, CancellationToken.None);
        Assert.Single(await AvisosAbertosDeWhatsApp());

        _rede.WhatsAppAlertaAtivo = false;
        await _db.SaveChangesAsync();
        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Assert.Empty(await AvisosAbertosDeWhatsApp());
    }

    [Fact]
    public async Task Falha_de_mais_de_uma_semana_nao_conta()
    {
        await CadastrarRede();
        Envio(Hoje.AddDays(-(SituacaoWhatsAppRede.DiasConsultados + 1)), SituacaoEnvioWhatsApp.Falha, "Número bloqueado");
        await _db.SaveChangesAsync();

        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Assert.Empty(await AvisosAbertosDeWhatsApp());
    }

    [Fact]
    public async Task Falha_de_outra_rede_nao_abre_aviso_nesta()
    {
        await CadastrarRede();
        var outra = new Cliente { Nome = "Outra Rede", WhatsAppAlertaAtivo = true };
        _db.Clientes.Add(outra);
        await _db.SaveChangesAsync();
        Envio(Hoje, SituacaoEnvioWhatsApp.Enviado);
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número bloqueado", outra.Id);
        await _db.SaveChangesAsync();

        await Avisos().AtualizarAsync(null, CancellationToken.None);

        Aviso aviso = Assert.Single(await AvisosAbertosDeWhatsApp());
        Assert.Equal(outra.Id, aviso.ClienteId);
    }

    [Fact]
    public async Task Saude_mostra_o_ultimo_dia_e_marca_a_rede_com_atencao()
    {
        await CadastrarRede();
        Envio(Hoje.AddDays(-1), SituacaoEnvioWhatsApp.Enviado);
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Número sem WhatsApp");
        Envio(Hoje, SituacaoEnvioWhatsApp.Falha, "Evolution não respondeu");
        await _db.SaveChangesAsync();

        SaudeDto saude = await Saude().ObterAsync(CancellationToken.None);

        SaudeRedeDto rede = Assert.Single(saude.Redes);
        Assert.True(rede.Atencao);
        Assert.NotNull(rede.WhatsApp);
        Assert.Equal(Hoje, rede.WhatsApp!.UltimoDia);
        Assert.Equal(0, rede.WhatsApp.Enviados);
        Assert.Equal(2, rede.WhatsApp.Falhas);
        Assert.True(rede.WhatsApp.Falhando);
        Assert.NotNull(rede.WhatsApp.UltimoErro);
    }

    [Fact]
    public async Task Saude_sem_falha_nao_traz_erro_e_rede_sem_whatsapp_vem_sem_o_bloco()
    {
        await CadastrarRede();
        var semWhatsApp = new Cliente { Nome = "Rede Sem WhatsApp" };
        _db.Clientes.Add(semWhatsApp);
        await _db.SaveChangesAsync();
        Envio(Hoje, SituacaoEnvioWhatsApp.Enviado);
        await _db.SaveChangesAsync();

        SaudeDto saude = await Saude().ObterAsync(CancellationToken.None);

        SaudeRedeDto comWhatsApp = saude.Redes.Single(r => r.ClienteId == _rede.Id);
        Assert.NotNull(comWhatsApp.WhatsApp);
        Assert.Equal(1, comWhatsApp.WhatsApp!.Enviados);
        Assert.False(comWhatsApp.WhatsApp.Falhando);
        Assert.Null(comWhatsApp.WhatsApp.UltimoErro);
        Assert.Null(saude.Redes.Single(r => r.ClienteId == semWhatsApp.Id).WhatsApp);
    }

    [Fact]
    public async Task Saude_rede_ligada_sem_envio_ainda_vem_com_bloco_vazio()
    {
        await CadastrarRede();

        SaudeDto saude = await Saude().ObterAsync(CancellationToken.None);

        SaudeWhatsAppDto? whatsApp = Assert.Single(saude.Redes).WhatsApp;
        Assert.NotNull(whatsApp);
        Assert.Null(whatsApp!.UltimoDia);
        Assert.False(whatsApp.Falhando);
    }
}
