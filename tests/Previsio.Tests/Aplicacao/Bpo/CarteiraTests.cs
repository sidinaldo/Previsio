using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Aplicacao.Avisos;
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
/// Carteira por operador fora das telas de consulta: cadastro do acesso, cliente final sem operador e
/// os alertas, avisos e resumo, que para quem é restrito só trazem os clientes finais dele.
/// </summary>
public class CarteiraTests
{
    // Quarta-feira, 11/11/2026, 09h em Brasília
    private static readonly DateTime Hoje = new DateTime(2026, 11, 11);
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly EnvioEmailDeTeste _email = new EnvioEmailDeTeste();
    private readonly WhatsAppDeTeste _whatsapp = new WhatsAppDeTeste();
    private readonly IConfiguration _configuracao = new ConfigurationBuilder().Build();
    private readonly EscopoDados _escopo = EscopoDados.SemUsuario();
    private readonly PrevisioDbContext _db;
    private CenarioBpo _c = null!;

    public CarteiraTests()
    {
        // Como nos jobs: modo sistema, com o filtro global ligado
        _escopo.UsarSistema();
        _db = BancoComFiltro.Criar(_escopo, BancoComFiltro.NovoNome());
    }

    private async Task Cenario(bool carteiraSoAlfa)
    {
        _c = await CenarioBpo.CriarAsync(_db, Hoje);
        _relogio.Agora = new DateTimeOffset(2026, 11, 11, 9, 5, 0, TimeSpan.FromHours(-3));
        _c.Bpo.AlertaVencimentosHora = 9;
        _c.Bpo.ResumoSemanalDia = (int)DayOfWeek.Wednesday;
        _c.Bpo.ResumoSemanalHora = 9;
        await _db.SaveChangesAsync();
        if (carteiraSoAlfa)
        {
            Resultado<UsuarioDto> salvo = await Alterar(_c.UsuarioBpo, true, _c.Alfa.Id);
            Assert.True(salvo.Sucesso);
        }
        _db.ChangeTracker.Clear();
    }

    private Task<Resultado<UsuarioDto>> Alterar(Usuario usuario, bool? soCarteira, params int[] carteira)
    {
        var dados = new AlteracaoUsuarioDto { SoCarteira = soCarteira, Carteira = carteira.ToList() };
        return ServicosDeTeste.Usuarios(_db).AlterarAsync(UsuarioDeTeste.PrincipalAdmin(), usuario.Id, dados, CancellationToken.None);
    }

    private AvisosService Avisos()
    {
        return ServicosDeTeste.AvisosService(_db, _email, _configuracao, _relogio, NullLogger<AvisosService>.Instance, _escopo);
    }

    private string EmailDe(Usuario usuario)
    {
        return string.Join("\n", _email.Enviados.Where(m => m.Para == usuario.Email).Select(m => m.Assunto + m.Html + m.Texto));
    }

    private static void SoAlfa(string texto)
    {
        Assert.Contains("Alfa", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Beta", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("9.091,01", texto);
        Assert.DoesNotContain("8.080,08", texto);
        Assert.DoesNotContain("555,55", texto);
        Assert.DoesNotContain("Escritório BPO", texto);
    }

    [Fact]
    public async Task Gestor_liga_troca_e_desliga_a_carteira()
    {
        await Cenario(false);
        string carimbo = _c.UsuarioBpo.CarimboSeguranca;

        UsuarioDto ligado = (await Alterar(_c.UsuarioBpo, true, _c.Alfa.Id)).Valor!;
        string carimboLigado = (await _db.Usuarios.AsNoTracking().FirstAsync(u => u.Id == _c.UsuarioBpo.Id)).CarimboSeguranca;
        UsuarioDto trocado = (await Alterar(_c.UsuarioBpo, null, _c.Beta.Id, _c.Alfa.Id)).Valor!;
        string carimboTrocado = (await _db.Usuarios.AsNoTracking().FirstAsync(u => u.Id == _c.UsuarioBpo.Id)).CarimboSeguranca;
        UsuarioDto desligado = (await Alterar(_c.UsuarioBpo, false)).Valor!;

        Assert.True(ligado.SoCarteira);
        Assert.Equal(new[] { _c.Alfa.Id }, ligado.Carteira.ToArray());
        Assert.NotEqual(carimbo, carimboLigado);
        // Mudar só a lista vale na próxima chamada, sem derrubar a sessão
        Assert.Equal(carimboLigado, carimboTrocado);
        Assert.Equal(2, trocado.Carteira.Count);
        Assert.False(desligado.SoCarteira);
        Assert.Empty(_db.ClientesDaCarteira);
    }

    [Fact]
    public async Task Carteira_recusa_gestor_usuario_de_cliente_final_vazia_rede_comum_e_cliente_de_outra_rede()
    {
        await Cenario(false);
        var outro = new Cliente { Nome = "Outro BPO", EhBpo = true };
        outro.ClientesFinais.Add(new ClienteFinal { Nome = "De outro" });
        _db.Clientes.Add(outro);
        await _db.SaveChangesAsync();

        Assert.Equal(TipoResultado.Invalido, (await Alterar(_c.GestorBpo, true, _c.Alfa.Id)).Tipo);
        Assert.Equal(TipoResultado.Invalido, (await Alterar(_c.UsuarioAlfa, true, _c.Alfa.Id)).Tipo);
        Assert.Equal(TipoResultado.Invalido, (await Alterar(_c.UsuarioBpo, true)).Tipo);
        Assert.Equal(TipoResultado.Invalido, (await Alterar(_c.UsuarioRedeComum, true, _c.Alfa.Id)).Tipo);
        Assert.Equal(TipoResultado.NaoEncontrado, (await Alterar(_c.UsuarioBpo, true, outro.ClientesFinais[0].Id)).Tipo);
        _db.ChangeTracker.Clear();
        Assert.Empty(_db.ClientesDaCarteira);
        Assert.DoesNotContain(_db.Usuarios, u => u.SoCarteira);
    }

    [Fact]
    public async Task Virar_gestor_limpa_a_carteira()
    {
        await Cenario(true);

        Resultado<UsuarioDto> gestor = await ServicosDeTeste.Usuarios(_db).AlterarAsync(
            UsuarioDeTeste.PrincipalAdmin(), _c.UsuarioBpo.Id, new AlteracaoUsuarioDto { Perfil = "Gestor" }, CancellationToken.None);

        Assert.False(gestor.Valor!.SoCarteira);
        Assert.Empty(_db.ClientesDaCarteira);
    }

    [Fact]
    public async Task Cadastro_novo_ja_nasce_com_a_carteira()
    {
        await Cenario(false);
        var dados = new NovoUsuarioDto
        {
            Nome = "Nova", Email = "nova@bpo.com", Senha = "Senha@12345", Perfil = "Cliente", ClienteId = _c.Bpo.Id,
            SoCarteira = true, Carteira = new List<int> { _c.Beta.Id }
        };

        Resultado<UsuarioDto> nova = await ServicosDeTeste.Usuarios(_db).CriarAsync(UsuarioDeTeste.PrincipalAdmin(), dados, CancellationToken.None);

        Assert.True(nova.Valor!.SoCarteira);
        Assert.Equal(new[] { _c.Beta.Id }, _db.ClientesDaCarteira.Where(c => c.UsuarioId == nova.Valor.Id).Select(c => c.ClienteFinalId).ToArray());
    }

    [Fact]
    public async Task Cliente_final_sem_operador_so_e_marcado_quando_o_bpo_usa_carteiras()
    {
        await Cenario(false);
        List<ClienteFinalDto> sem = (await ServicosDeTeste.ClientesFinais(_db).ListarAsync(_c.Bpo.Id, CancellationToken.None)).Valor!;
        await Alterar(_c.UsuarioBpo, true, _c.Alfa.Id);
        List<ClienteFinalDto> com = (await ServicosDeTeste.ClientesFinais(_db).ListarAsync(_c.Bpo.Id, CancellationToken.None)).Valor!;

        Assert.DoesNotContain(sem, f => f.SemOperador);
        Assert.Equal(new[] { "Analista BPO" }, com.Single(f => f.Id == _c.Alfa.Id).Operadores.ToArray());
        Assert.False(com.Single(f => f.Id == _c.Alfa.Id).SemOperador);
        Assert.True(com.Single(f => f.Id == _c.Beta.Id).SemOperador);
    }

    [Fact]
    public async Task Alerta_de_vencimentos_por_email_so_da_carteira_e_o_gestor_recebe_todos()
    {
        await Cenario(true);
        // As contas do cenário vencem em 3 dias: o alerta de amanhã é o de 13/11
        _relogio.Agora = new DateTimeOffset(2026, 11, 13, 9, 0, 0, TimeSpan.FromHours(-3));
        AlertaVencimentosService alerta = ServicosDeTeste.AlertaVencimentosService(
            _db, _email, _configuracao, _relogio, NullLogger<AlertaVencimentosService>.Instance);

        await alerta.EnviarDevidosAsync(CancellationToken.None);

        SoAlfa(EmailDe(_c.UsuarioBpo));
        string gestor = EmailDe(_c.GestorBpo);
        Assert.Contains("Alfa", gestor);
        Assert.Contains("Beta", gestor);
        Assert.Contains("555,55", gestor);
    }

    [Fact]
    public async Task Resumo_por_email_so_da_carteira()
    {
        await Cenario(true);
        ResumoSemanalService resumo = ServicosDeTeste.ResumoSemanalService(
            _db, Avisos(), _email, _configuracao, _relogio, NullLogger<ResumoSemanalService>.Instance, null, _escopo);

        await resumo.EnviarDevidosAsync(CancellationToken.None);

        SoAlfa(EmailDe(_c.UsuarioBpo));
        Assert.Contains("Beta", EmailDe(_c.GestorBpo));
    }

    [Fact]
    public async Task Avisos_por_email_so_da_carteira()
    {
        await Cenario(true);

        await Avisos().AtualizarAsync(null, CancellationToken.None);
        await Avisos().EnviarNovosAsync(CancellationToken.None);

        SoAlfa(EmailDe(_c.UsuarioBpo));
        Assert.Contains("Beta", EmailDe(_c.GestorBpo), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Whatsapp_de_vencimentos_tem_o_texto_da_carteira_de_cada_um()
    {
        await Cenario(true);
        Usuario analista = await _db.Usuarios.FirstAsync(u => u.Id == _c.UsuarioBpo.Id);
        Usuario gestor = await _db.Usuarios.FirstAsync(u => u.Id == _c.GestorBpo.Id);
        analista.WhatsAppTelefone = "5584999990001";
        analista.WhatsAppOptIn = true;
        gestor.WhatsAppTelefone = "5584999990002";
        gestor.WhatsAppOptIn = true;
        Cliente rede = await _db.Clientes.FirstAsync(c => c.Id == _c.Bpo.Id);
        rede.WhatsAppAlertaAtivo = true;
        rede.WhatsAppAntecedenciaDias = 3;
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        await ServicosDeTeste.AlertaWhatsAppService(_db, _whatsapp, _configuracao, _relogio, _escopo).EnviarDevidosAsync(CancellationToken.None);

        SoAlfa(_whatsapp.Enviados.Single(e => e.Telefone == "5584999990001").Texto);
        Assert.Contains("9.091,01", _whatsapp.Enviados.Single(e => e.Telefone == "5584999990002").Texto);
    }
}
