using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Fila;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Bpo;

/// <summary>
/// Fila do dia do BPO: ordem, agrupamento das contas, adiamento e recorte da carteira. O banco é o da API,
/// com o filtro global.
/// </summary>
public class FilaTests
{
    private static readonly DateTime Hoje = new DateTime(2026, 11, 11);
    private readonly string _nome = BancoComFiltro.NovoNome();
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly PrevisioDbContext _tudo;
    private CenarioBpo _c = null!;

    public FilaTests()
    {
        var sistema = EscopoDados.SemUsuario();
        sistema.UsarSistema();
        _tudo = BancoComFiltro.Criar(sistema, _nome);
    }

    private async Task Cenario()
    {
        _c = await CenarioBpo.CriarAsync(_tudo, Hoje);
        Em(0);
    }

    private void Em(int dias)
    {
        _relogio.Agora = new DateTimeOffset(2026, 11, 11, 9, 0, 0, TimeSpan.FromHours(-3)).AddDays(dias);
    }

    private ClaimsPrincipal Gestor()
    {
        return UsuarioDeTeste.Principal(_c.GestorBpo.Id, "Gestor", _c.Bpo.Id);
    }

    private ClaimsPrincipal SoAlfa()
    {
        return UsuarioDeTeste.PrincipalDaCarteira(_c.Bpo.Id, _c.UsuarioBpo.Id, _c.Alfa.Id);
    }

    // Um contexto por chamada, como na API
    private FilaService Servico(ClaimsPrincipal usuario)
    {
        var escopo = new EscopoDados(() => usuario);
        PrevisioDbContext db = BancoComFiltro.Criar(escopo, _nome);
        var avisos = ServicosDeTeste.AvisosService(
            db, new EnvioEmailDeTeste(), new ConfigurationBuilder().Build(), _relogio,
            NullLogger<Previsio.Aplicacao.Avisos.AvisosService>.Instance, escopo);
        return ServicosDeTeste.Fila(db, avisos, _relogio);
    }

    private async Task<FilaDto> Fila(ClaimsPrincipal usuario, int? clienteFinalId = null)
    {
        return (await Servico(usuario).ObterAsync(_c.Bpo.Id, clienteFinalId, CancellationToken.None)).Valor!;
    }

    private Task<Resultado<bool>> Adiar(ClaimsPrincipal usuario, int dias, params string[] chaves)
    {
        var dados = new AdiarFilaDto { Chaves = chaves.ToList(), Ate = _relogio.Agora.Date.AddDays(dias), Motivo = "Cliente paga na sexta" };
        return Servico(usuario).AdiarAsync(_c.Bpo.Id, _c.GestorBpo.Id, dados, CancellationToken.None);
    }

    private void Conta(Empresa empresa, int dias, decimal valor, long erpId)
    {
        _tudo.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = empresa.Id, ErpId = erpId, Vencimento = Hoje.AddDays(dias), Valor = valor, Situacao = SituacaoConta.EmAberto
        });
    }

    [Fact]
    public async Task Junta_tudo_na_ordem_com_as_contas_agrupadas_por_empresa()
    {
        await Cenario();
        _c.A2.ErpRefreshTokenProtegido = null;
        _c.A1.CertificadoPfxProtegido = "x";
        _c.A1.CertificadoSenhaProtegida = "x";
        _c.A1.CertificadoValidoAte = Hoje.AddDays(20);
        _c.A1.Uf = "RN";
        Conta(_c.A1, -1, 10m, 901);
        Conta(_c.A1, -2, 20m, 902);
        Conta(_c.B2, 0, 30m, 903);
        Conta(_c.B2, 1, 40m, 904);
        Conta(_c.B2, 2, 50m, 905);
        await _tudo.SaveChangesAsync();

        FilaDto fila = await Fila(Gestor());

        Assert.Equal(
            new[] { "Conexoes", "ContasVencidas", "ContasVencidas", "ContasHoje", "Notas", "Notas", "ContasProximas", "CertificadoVencendo" },
            fila.Itens.Select(i => i.Tipo).ToArray());
        // A vencida há mais tempo primeiro
        Assert.Equal("1 conta vencida: Beta Centro", fila.Itens[1].Titulo);
        ItemFilaDto alfa = fila.Itens[2];
        Assert.Equal("2 contas vencidas: Alfa Matriz", alfa.Titulo);
        Assert.Equal(30m, alfa.Valor);
        Assert.Equal(2, alfa.Chaves.Count);
        Assert.Equal("Auto Peças Alfa", alfa.ClienteFinalNome);
        Assert.Equal("/pages/contas-pagar?empresaId=" + _c.A1.Id + "&situacao=Vencidas", alfa.Link);
        Assert.EndsWith("&situacao=Abertas&de=2026-11-11&ate=2026-11-11", fila.Itens[3].Link);
        Assert.Contains(fila.Itens, i => i.Link == "/pages/notas-pendentes?busca=1001" && i.Valor == 101.11m);
        Assert.Equal("1 conta vence até 12/11: Beta Bairro", fila.Itens[6].Titulo);
        Assert.StartsWith("Certificado A1 vence em ", fila.Itens[7].Titulo);
        Assert.Empty(fila.Adiados);
    }

    [Fact]
    public async Task Carteira_e_filtro_mostram_so_o_cliente_final()
    {
        await Cenario();
        Conta(_c.A1, 0, 10m, 901);
        await _tudo.SaveChangesAsync();

        FilaDto carteira = await Fila(SoAlfa());
        FilaDto filtro = await Fila(Gestor(), _c.Beta.Id);

        Assert.NotEmpty(carteira.Itens);
        Assert.All(carteira.Itens, i => Assert.Equal(_c.Alfa.Id, i.ClienteFinalId));
        Assert.NotEmpty(filtro.Itens);
        Assert.All(filtro.Itens, i => Assert.Equal(_c.Beta.Id, i.ClienteFinalId));
        // Olhar a fila com a carteira não fecha os avisos dos outros
        Assert.Contains(await _tudo.Avisos.AsNoTracking().ToListAsync(), a => a.EmpresaId == _c.B1.Id && a.ResolvidoEm == null);
    }

    [Fact]
    public async Task Adiar_vale_para_a_equipe_ate_a_data_e_conta_nova_aparece()
    {
        await Cenario();
        Conta(_c.A1, -1, 10m, 901);
        await _tudo.SaveChangesAsync();
        string chave = "conta:" + _c.A1.Id + ":901";

        Assert.True((await Adiar(SoAlfa(), 2, chave)).Sucesso);
        Conta(_c.A1, -1, 20m, 902);
        await _tudo.SaveChangesAsync();
        FilaDto depois = await Fila(Gestor());
        Em(2);
        FilaDto naData = await Fila(Gestor());

        ItemFilaDto nova = Assert.Single(depois.Itens, i => i.EmpresaId == _c.A1.Id && i.Tipo == "ContasVencidas");
        Assert.Equal(20m, nova.Valor);
        ItemFilaDto adiado = Assert.Single(depois.Adiados);
        Assert.Equal(new[] { chave }, adiado.Chaves.ToArray());
        Assert.Equal("Cliente paga na sexta", adiado.Motivo);
        Assert.Equal(Hoje.AddDays(2), adiado.AdiadoAte);
        Assert.Equal("Gestora BPO", adiado.AdiadoPor);
        Assert.Empty(naData.Adiados);
        Assert.Equal(30m, Assert.Single(naData.Itens, i => i.EmpresaId == _c.A1.Id && i.Tipo == "ContasVencidas").Valor);
    }

    [Fact]
    public async Task Carteira_nao_adia_nem_devolve_o_de_outro_cliente()
    {
        await Cenario();
        string deBeta = (await Fila(Gestor())).Itens.First(i => i.Tipo == "ContasVencidas").Chaves[0];

        Resultado<bool> adiar = await Adiar(SoAlfa(), 2, deBeta);
        Assert.Equal(TipoResultado.NaoEncontrado, adiar.Tipo);
        Assert.True((await Adiar(Gestor(), 2, deBeta)).Sucesso);
        var retomar = new RetomarFilaDto { Chaves = new List<string> { deBeta } };
        Assert.Equal(TipoResultado.NaoEncontrado, (await Servico(SoAlfa()).RetomarAsync(_c.Bpo.Id, retomar, CancellationToken.None)).Tipo);
        Assert.Empty((await Fila(SoAlfa())).Adiados);
        Assert.True((await Servico(Gestor()).RetomarAsync(_c.Bpo.Id, retomar, CancellationToken.None)).Sucesso);
        Assert.Empty(_tudo.AdiamentosFila);
    }

    [Fact]
    public async Task Problema_resolvido_que_volta_nao_fica_escondido_pelo_adiamento_antigo()
    {
        await Cenario();
        _c.A1.ErpRefreshTokenProtegido = null;
        await _tudo.SaveChangesAsync();
        string chave = (await Fila(Gestor())).Itens.Single(i => i.Tipo == "Conexoes").Chaves[0];
        await Adiar(Gestor(), 30, chave);
        Assert.DoesNotContain((await Fila(Gestor())).Itens, i => i.Tipo == "Conexoes");

        Em(1);
        _c.A1.ErpRefreshTokenProtegido = "x";
        await _tudo.SaveChangesAsync();
        FilaDto resolvido = await Fila(Gestor());
        Em(2);
        _c.A1.ErpRefreshTokenProtegido = null;
        await _tudo.SaveChangesAsync();
        FilaDto voltou = await Fila(Gestor());

        Assert.Empty(resolvido.Adiados);
        Assert.Contains(voltou.Itens, i => i.Tipo == "Conexoes");
    }

    [Fact]
    public async Task Adiar_exige_data_no_limite_motivo_e_item_na_fila()
    {
        await Cenario();
        string chave = (await Fila(Gestor())).Itens[0].Chaves[0];

        Assert.Equal(FilaService.MensagemData, (await Adiar(Gestor(), 0, chave)).Mensagem);
        Assert.Equal(FilaService.MensagemData, (await Adiar(Gestor(), 91, chave)).Mensagem);
        Assert.Equal(FilaService.MensagemForaDaFila, (await Adiar(Gestor(), 1, "conta:1:999")).Mensagem);
        var semMotivo = new AdiarFilaDto { Chaves = new List<string> { chave }, Ate = Hoje.AddDays(1), Motivo = " " };
        Assert.Equal(FilaService.MensagemMotivo, (await Servico(Gestor()).AdiarAsync(_c.Bpo.Id, 1, semMotivo, CancellationToken.None)).Mensagem);
    }

    [Fact]
    public async Task Configuracao_escolhe_tipos_e_dias_e_valida()
    {
        await Cenario();
        var configuracao = new ConfiguracaoFilaService(new Repositorio<Cliente>(_tudo));
        ConfiguracaoFilaDto padrao = (await configuracao.ObterAsync(_c.Bpo.Id, CancellationToken.None)).Valor!;
        Assert.Equal(6, padrao.Tipos!.Count);
        Assert.Equal(1, padrao.DiasContas);
        Assert.Equal(30, padrao.DiasCertificado);
        Assert.False(padrao.TelaInicial);

        var dados = new ConfiguracaoFilaDto { Tipos = new List<string> { "ContasProximas" }, DiasContas = 3, DiasCertificado = 10, TelaInicial = true };
        Assert.True((await configuracao.AlterarAsync(_c.Bpo.Id, dados, CancellationToken.None)).Sucesso);
        FilaDto fila = await Fila(Gestor());

        // As contas do cenário vencem em 3 dias, uma empresa por item
        Assert.Equal(5, fila.Itens.Count);
        Assert.All(fila.Itens, i => Assert.Equal("ContasProximas", i.Tipo));
        foreach (var ruim in new[]
        {
            new ConfiguracaoFilaDto { Tipos = new List<string>(), DiasContas = 1, DiasCertificado = 1 },
            new ConfiguracaoFilaDto { Tipos = new List<string> { "9" }, DiasContas = 1, DiasCertificado = 1 },
            new ConfiguracaoFilaDto { Tipos = padrao.Tipos, DiasContas = 16, DiasCertificado = 1 },
            new ConfiguracaoFilaDto { Tipos = padrao.Tipos, DiasContas = 1, DiasCertificado = 0 }
        })
        {
            Assert.Equal(TipoResultado.Invalido, (await configuracao.AlterarAsync(_c.Bpo.Id, ruim, CancellationToken.None)).Tipo);
        }
        Assert.Equal(TipoResultado.Invalido, (await configuracao.ObterAsync(_c.RedeComum.Id, CancellationToken.None)).Tipo);
    }

    [Fact]
    public async Task Rede_comum_nao_tem_fila()
    {
        await Cenario();
        ClaimsPrincipal carla = UsuarioDeTeste.Principal(_c.UsuarioRedeComum.Id, "Cliente", _c.RedeComum.Id);

        Assert.Equal(TipoResultado.Invalido, (await Servico(carla).ObterAsync(_c.RedeComum.Id, null, CancellationToken.None)).Tipo);
        Assert.Equal(TipoResultado.NaoEncontrado, (await Servico(carla).ObterAsync(_c.Bpo.Id, null, CancellationToken.None)).Tipo);
    }
}
