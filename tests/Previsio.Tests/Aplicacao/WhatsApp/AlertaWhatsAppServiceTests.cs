using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Core.Entidades;
using Previsio.Core.Pagamento;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.WhatsApp;

/// <summary>
/// Alerta de vencimentos por WhatsApp com o provedor de mentira: antecedência, opt-in, uma
/// mensagem por dia, horário e falha do provedor sem afetar o e-mail.
/// </summary>
public class AlertaWhatsAppServiceTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly WhatsAppDeTeste _whatsapp = new WhatsAppDeTeste();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    // 11/11/2026, 09h em Brasília
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly IConfiguration _configuracao = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { { "Front:Url", "https://previsio.softioconsultoria.com.br/#" } })
        .Build();

    private Cliente _rede = null!;
    private Empresa _loja = null!;
    private int _erpId = 1;

    private static readonly DateTime Hoje = new DateTime(2026, 11, 11);

    private async Task CadastrarRede(int antecedencia = 1, bool whatsAppAtivo = true)
    {
        _rede = new Cliente
        {
            Nome = "Rede Auto Center", AlertaVencimentosHora = 9, WhatsAppAlertaAtivo = whatsAppAtivo, WhatsAppAntecedenciaDias = antecedencia
        };
        _db.Clientes.Add(_rede);
        await _db.SaveChangesAsync();
        _loja = new Empresa { ClienteId = _rede.Id, Nome = "Loja Centro", Cnpj = "11222333000181", ErpRefreshTokenProtegido = "x" };
        _db.Empresas.Add(_loja);
        await _db.SaveChangesAsync();
    }

    private Usuario Usuario(string nome, string? telefone, bool optIn, PerfilUsuario perfil = PerfilUsuario.Cliente, bool ativo = true, int? clienteId = null)
    {
        var usuario = new Usuario
        {
            Nome = nome, Email = nome.ToLowerInvariant() + "@rede.com", SenhaHash = "x", Perfil = perfil, Ativo = ativo,
            ClienteId = perfil == PerfilUsuario.Admin ? null : (clienteId ?? _rede.Id),
            WhatsAppTelefone = telefone, WhatsAppOptIn = optIn
        };
        _db.Usuarios.Add(usuario);
        return usuario;
    }

    private void Conta(int diasAPartirDeHoje, decimal valor, string fornecedor = "ALFA", long? forma = null)
    {
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = _loja.Id, ErpId = _erpId++, Vencimento = Hoje.AddDays(diasAPartirDeHoje), Valor = valor,
            Situacao = SituacaoConta.EmAberto, FornecedorNome = fornecedor, FormaPagamentoErpId = forma
        });
    }

    private void Em(DateTime diaLocal, int horaLocal)
    {
        // Brasília = UTC-3
        _relogio.Agora = new DateTimeOffset(diaLocal.Year, diaLocal.Month, diaLocal.Day, horaLocal, 5, 0, TimeSpan.FromHours(-3));
    }

    private AlertaWhatsAppService Servico()
    {
        return ServicosDeTeste.AlertaWhatsAppService(_db, _whatsapp, _configuracao, _relogio);
    }

    private AlertaVencimentosService ServicoEmail()
    {
        return ServicosDeTeste.AlertaVencimentosService(_db, _email, _configuracao, _relogio, NullLogger<AlertaVencimentosService>.Instance, _whatsapp);
    }

    [Fact]
    public async Task Rede_bpo_manda_whatsapp_so_aos_usuarios_do_bpo_e_nunca_ao_cliente_final()
    {
        await CadastrarRede();
        _rede.EhBpo = true;
        var clienteFinal = new ClienteFinal { ClienteId = _rede.Id, Nome = "Auto Peças Alfa", DestinoAlertas = DestinoAlertasBpo.Ambos };
        _db.ClientesFinais.Add(clienteFinal);
        await _db.SaveChangesAsync();
        Usuario("Bia BPO", "5584999990001", optIn: true);
        Usuario usuarioDoCliente = Usuario("Ana Alfa", "5584999990002", optIn: true);
        usuarioDoCliente.ClienteFinalId = clienteFinal.Id;
        Conta(1, 900m, "ALFA DISTRIBUIDORA");
        await _db.SaveChangesAsync();
        Em(Hoje, 9);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(new[] { "5584999990001" }, _whatsapp.Enviados.Select(e => e.Telefone).ToArray());
    }

    // ---------------------------------------------------------------- antecedência e duplicidade

    [Fact]
    public async Task Antecedencia_de_3_dias_avisa_3_dias_antes_1_dia_antes_e_no_dia_sem_duplicar()
    {
        await CadastrarRede(antecedencia: 3);
        Usuario("Ana", "5584999990000", optIn: true);
        DateTime vencimento = Hoje.AddDays(3);
        Conta(3, 1500m, "ALFA DISTRIBUIDORA");
        await _db.SaveChangesAsync();

        var diasComMensagem = new List<DateTime>();
        for (DateTime dia = Hoje; dia <= vencimento; dia = dia.AddDays(1))
        {
            Em(dia, 9);
            int antes = _whatsapp.Enviados.Count;
            await Servico().EnviarDevidosAsync(CancellationToken.None);
            // O job roda de novo na mesma hora (Hangfire repetiu): não duplica
            await Servico().EnviarDevidosAsync(CancellationToken.None);
            int novas = _whatsapp.Enviados.Count - antes;
            Assert.True(novas <= 1, "mais de uma mensagem no dia " + dia.ToString("dd/MM"));
            if (novas == 1)
            {
                diasComMensagem.Add(dia);
                Assert.Contains("ALFA DISTRIBUIDORA", _whatsapp.Enviados.Last().Texto);
            }
        }

        // 3 dias antes (11/11), 1 dia antes (13/11) e no dia (14/11); 2 dias antes (12/11) não
        Assert.Equal(new[] { Hoje, Hoje.AddDays(2), Hoje.AddDays(3) }, diasComMensagem.ToArray());
        Assert.Contains("Vencem em 3 dias (14/11)", _whatsapp.Enviados[0].Texto);
        Assert.Contains("Vencem amanhã", _whatsapp.Enviados[1].Texto);
        Assert.Contains("Vencem hoje", _whatsapp.Enviados[2].Texto);
        Assert.Equal(3, _db.EnviosWhatsApp.Count(e => e.Situacao == SituacaoEnvioWhatsApp.Enviado));
    }

    [Fact]
    public async Task Antecedencia_de_1_dia_e_o_mesmo_de_hoje_e_amanha_do_email()
    {
        await CadastrarRede(antecedencia: 1);
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(3, 1500m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        // Vence em 3 dias e a rede escolheu 1: hoje não há o que avisar
        Assert.Empty(_whatsapp.Enviados);
    }

    // ---------------------------------------------------------------- conteúdo

    [Fact]
    public async Task Mensagem_separa_precisa_pagar_e_sai_sozinho_e_traz_o_link_do_painel()
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990000", optIn: true);
        _db.FormasPagamento.Add(new FormaPagamento
        {
            EmpresaId = _loja.Id, ErpId = 71, Descricao = "Débito automático", TipoPagamento = 99, Situacao = 1, Grupo = GruposFormaPagamento.DebitoAutomatico
        });
        Conta(0, 1000m, "ENERGIA SA", forma: 71);
        Conta(0, 500m, "ALFA");
        Conta(-3, 200m, "BETA");
        await _db.SaveChangesAsync();
        Em(Hoje, 9);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        string texto = _whatsapp.Enviados.Single().Texto;
        Assert.StartsWith("*Previsio* · Vencimentos · Rede Auto Center · 11/11/2026", texto);
        Assert.Contains("Olá, Ana.", texto);
        Assert.Contains("*Vencem hoje: R$ 1.500,00* (2 contas)", texto);
        Assert.Contains("Precisa pagar R$ 500,00 · Sai sozinho da conta (débito automático) R$ 1.000,00", texto);
        Assert.Contains("1 conta vencida em aberto", texto);
        Assert.Contains("Abrir o painel: https://previsio.softioconsultoria.com.br/#/pages/painel", texto);
        Assert.Equal("5584999990000", _whatsapp.Enviados.Single().Telefone);
    }

    // ---------------------------------------------------------------- quem recebe

    [Fact]
    public async Task So_usuarios_ativos_nao_admin_da_rede_com_telefone_e_opt_in()
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990001", optIn: true);
        Usuario("SemOptIn", "5584999990002", optIn: false);
        Usuario("SemTelefone", null, optIn: true);
        Usuario("Inativo", "5584999990003", optIn: true, ativo: false);
        Usuario("Admin", "5584999990004", optIn: true, perfil: PerfilUsuario.Admin);
        Usuario("Gestora", "5584999990005", optIn: true, perfil: PerfilUsuario.Gestor);
        var outraRede = new Cliente { Nome = "Outra rede" };
        _db.Clientes.Add(outraRede);
        await _db.SaveChangesAsync();
        Usuario("DeOutraRede", "5584999990006", optIn: true, clienteId: outraRede.Id);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(new[] { "5584999990001", "5584999990005" }, _whatsapp.Enviados.Select(e => e.Telefone).OrderBy(t => t).ToArray());
    }

    // ---------------------------------------------------------------- horário

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(23)]
    public async Task Nunca_envia_fora_da_hora_escolhida(int hora)
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, hora);

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Empty(_whatsapp.Enviados);
        Assert.Empty(_db.EnviosWhatsApp);
    }

    // ---------------------------------------------------------------- desligado

    [Fact]
    public async Task WhatsApp_desligado_fica_so_no_email_sem_erro()
    {
        await CadastrarRede(whatsAppAtivo: false);
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);

        await ServicoEmail().EnviarDevidosAsync(CancellationToken.None);
        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Single(_email.Enviados);
        Assert.Empty(_whatsapp.Enviados);
        Assert.Equal(0, _whatsapp.Chamadas);
    }

    [Fact]
    public async Task Servidor_sem_provedor_configurado_nao_faz_nada()
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);
        _whatsapp.Configurado = false;

        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Equal(0, _whatsapp.Chamadas);
    }

    // ---------------------------------------------------------------- falha do provedor

    [Fact]
    public async Task Falha_do_provedor_fica_registrada_e_nao_impede_o_email()
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);
        _whatsapp.Falhar = true;

        // O WhatsApp falha e não lança; o e-mail do mesmo dia sai normalmente
        await Servico().EnviarDevidosAsync(CancellationToken.None);
        await ServicoEmail().EnviarDevidosAsync(CancellationToken.None);

        Assert.Single(_email.Enviados);
        EnvioWhatsApp registro = _db.EnviosWhatsApp.Single();
        Assert.Equal(SituacaoEnvioWhatsApp.Falha, registro.Situacao);
        Assert.Equal(1, registro.Tentativas);
        Assert.Equal("Evolution fora do ar", registro.Erro);
        Assert.Equal(TipoEnvioWhatsApp.Vencimentos, registro.Tipo);
    }

    [Fact]
    public async Task Depois_de_uma_falha_tenta_de_novo_ate_3_vezes_no_dia_e_para()
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);
        _whatsapp.Falhar = true;

        for (int i = 0; i < 5; i++)
        {
            await Servico().EnviarDevidosAsync(CancellationToken.None);
        }

        Assert.Equal(EnvioWhatsApp.MaximoTentativasPorDia, _whatsapp.Chamadas);
        Assert.Equal(EnvioWhatsApp.MaximoTentativasPorDia, _db.EnviosWhatsApp.Single().Tentativas);
    }

    [Fact]
    public async Task Falha_e_depois_sucesso_no_mesmo_dia_conta_uma_mensagem_so()
    {
        await CadastrarRede();
        Usuario("Ana", "5584999990000", optIn: true);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 9);

        _whatsapp.Falhar = true;
        await Servico().EnviarDevidosAsync(CancellationToken.None);
        _whatsapp.Falhar = false;
        await Servico().EnviarDevidosAsync(CancellationToken.None);
        await Servico().EnviarDevidosAsync(CancellationToken.None);

        Assert.Single(_whatsapp.Enviados);
        EnvioWhatsApp registro = _db.EnviosWhatsApp.Single();
        Assert.Equal(SituacaoEnvioWhatsApp.Enviado, registro.Situacao);
        Assert.Null(registro.Erro);
    }

    // ---------------------------------------------------------------- configuração

    [Fact]
    public async Task Configuracao_guarda_whatsapp_e_antecedencia_e_aceita_so_1_3_ou_7()
    {
        await CadastrarRede(whatsAppAtivo: false);
        Usuario("Ana", "5584999990000", optIn: true);
        await _db.SaveChangesAsync();

        var dados = new AlertasVencimentoDto
        {
            AvisoVencidasDias = 1, AlertaDiarioAtivo = true, AlertaDiarioHora = 9, WhatsAppAtivo = true, WhatsAppAntecedenciaDias = 7
        };
        Resultado<AlertasVencimentoDto> salvo = await ServicoEmail().AlterarAsync(_rede.Id, dados, CancellationToken.None);
        dados.WhatsAppAntecedenciaDias = 2;
        Resultado<AlertasVencimentoDto> invalido = await ServicoEmail().AlterarAsync(_rede.Id, dados, CancellationToken.None);
        // A tela antiga, sem os campos do WhatsApp, não desliga nada
        Resultado<AlertasVencimentoDto> semCampos = await ServicoEmail().AlterarAsync(
            _rede.Id, new AlertasVencimentoDto { AvisoVencidasDias = 2, AlertaDiarioAtivo = true, AlertaDiarioHora = 8 }, CancellationToken.None);

        Assert.True(salvo.Valor!.WhatsAppAtivo);
        Assert.Equal(7, salvo.Valor.WhatsAppAntecedenciaDias);
        Assert.True(salvo.Valor.WhatsAppDisponivel);
        Assert.Equal(1, salvo.Valor.WhatsAppDestinatarios);
        Assert.Equal(TipoResultado.Invalido, invalido.Tipo);
        Assert.True(semCampos.Valor!.WhatsAppAtivo);
        Assert.Equal(7, semCampos.Valor.WhatsAppAntecedenciaDias);
        Assert.Equal(2, semCampos.Valor.AvisoVencidasDias);
    }

    // ---------------------------------------------------------------- teste manual

    [Fact]
    public async Task Teste_vai_so_para_quem_clicou_e_nao_conta_como_o_envio_do_dia()
    {
        await CadastrarRede();
        Usuario ana = Usuario("Ana", "5584999990000", optIn: true);
        Usuario semNumero = Usuario("Bia", null, optIn: false);
        Conta(0, 100m);
        await _db.SaveChangesAsync();
        Em(Hoje, 15);

        Resultado ok = await Servico().EnviarTesteAsync(_rede.Id, ana.Id, CancellationToken.None);
        Resultado semCadastro = await Servico().EnviarTesteAsync(_rede.Id, semNumero.Id, CancellationToken.None);
        _whatsapp.Falhar = true;
        Resultado falha = await Servico().EnviarTesteAsync(_rede.Id, ana.Id, CancellationToken.None);

        Assert.Equal(TipoResultado.Sucesso, ok.Tipo);
        Assert.Single(_whatsapp.Enviados);
        Assert.Empty(_db.EnviosWhatsApp);
        Assert.Equal(AlertaWhatsAppService.MensagemSemTelefone, semCadastro.Mensagem);
        Assert.Equal(AlertaWhatsAppService.MensagemFalhaEnvio, falha.Mensagem);
    }
}
