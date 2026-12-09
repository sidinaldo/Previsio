using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.BuscaSefaz;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Aplicacao.Saude;
using Previsio.Core.Entidades;
using Previsio.Core.NFe;
using Previsio.Core.Sefaz;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.BuscaSefaz;

/// <summary>
/// Tela Saúde com a busca na SEFAZ de cada empresa e a caixa do Previsio, e o aviso SefazFalhando:
/// certificado vencido e falta de UF na hora; certificado que não abre, recusa e 656 pela última busca.
/// </summary>
public class SaudeEAvisoSefazTests
{
    private const string Cnpj = "11222333000262";
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());
    // Quarta, 11/11/2026
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly SefazDeTeste _sefaz = new SefazDeTeste();

    private sealed class AgendaVazia : IAgendaJobs
    {
        public List<ExecucaoAgendada> Agendados()
        {
            return new List<ExecucaoAgendada>();
        }
    }

    private Empresa Loja(string? uf = "MG", bool certificado = true)
    {
        var rede = new Cliente();
        rede.Nome = "Rede Alfa";
        rede.CodigoEncaminhamento = "aaaaaaaaaa";
        _db.Clientes.Add(rede);
        _db.SaveChanges();
        var loja = new Empresa();
        loja.ClienteId = rede.Id;
        loja.Nome = "Loja Centro";
        loja.Cnpj = Cnpj;
        loja.SefazUltimoNsu = "000000000000100";
        _db.Empresas.Add(loja);
        _db.SaveChanges();
        if (certificado)
        {
            Resultado<EmpresaDto> salvo = ServicosDeTeste.Certificados(_db, _protetor)
                .SalvarAsync(loja.Id, CertificadoDeTeste.Pfx(Cnpj), CertificadoDeTeste.Senha, "MG", CancellationToken.None).Result;
            Assert.True(salvo.Sucesso, salvo.Mensagem);
            loja.Uf = uf;
            _db.SaveChanges();
        }
        return loja;
    }

    private AvisosService Avisos()
    {
        return ServicosDeTeste.AvisosService(_db, new EnvioEmailDeTeste(), new ConfigurationBuilder().Build(), _relogio, NullLogger<AvisosService>.Instance);
    }

    private async Task<SaudeDto> SaudeAsync(CaixaPrevisioOptions? caixa = null)
    {
        return await ServicosDeTeste.SaudeService(_db, Avisos(), new AgendaVazia(), _relogio, caixa).ObterAsync(CancellationToken.None);
    }

    private async Task<List<Aviso>> AvisosSefazAsync()
    {
        await Avisos().AtualizarAsync(null, CancellationToken.None);
        return _db.Avisos.Where(a => a.Tipo == TipoAviso.SefazFalhando && a.ResolvidoEm == null).ToList();
    }

    private BuscaCompletaSefazService Busca()
    {
        return new BuscaCompletaSefazService(
            new Repositorio<Cliente>(_db), new Repositorio<Empresa>(_db), new Repositorio<NotaFiscal>(_db), _sefaz,
            ServicosDeTeste.Certificados(_db, _protetor), ServicosDeTeste.RegistroNotaService(_db), new LeitorNFe(), _relogio,
            Options.Create(new BuscaSefazOptions()), NullLogger<BuscaCompletaSefazService>.Instance);
    }

    [Fact]
    public async Task Saude_mostra_por_empresa_a_ultima_busca_o_ultimo_NSU_e_a_situacao()
    {
        Loja();
        RetornoSefaz nada = SefazDeTeste.Retorno("137", "Nenhum documento localizado");
        nada.UltimoNsu = "000000000000120";
        _sefaz.ResponderDistribuicao(Cnpj, nada);
        await Busca().ExecutarAsync(CancellationToken.None);

        SaudeDto saude = await SaudeAsync();

        SaudeSefazDto sefaz = saude.Redes.Single().Empresas.Single().Sefaz;
        Assert.True(sefaz.BuscaAtiva);
        Assert.Equal("Proprio", sefaz.Certificado);
        Assert.Equal("MG", sefaz.Uf);
        Assert.True(sefaz.Iniciada);
        Assert.Equal("000000000000120", sefaz.UltimoNsu);
        Assert.Equal(_relogio.Agora.UtcDateTime, sefaz.UltimaBuscaEm);
        Assert.NotNull(sefaz.ProximaBuscaEm);
        Assert.NotNull(sefaz.Situacao);
        Assert.False(sefaz.Falhando);
        Assert.Null(sefaz.Problema);
        Assert.Empty(await AvisosSefazAsync());
    }

    [Fact]
    public async Task Certificado_vencido_aparece_na_saude_e_abre_aviso_na_hora()
    {
        Empresa loja = Loja();
        loja.CertificadoValidoAte = new DateTime(2026, 10, 31, 0, 0, 0, DateTimeKind.Utc);
        _db.SaveChanges();

        SaudeDto saude = await SaudeAsync();
        List<Aviso> avisos = await AvisosSefazAsync();

        SaudeSefazDto sefaz = saude.Redes.Single().Empresas.Single().Sefaz;
        Assert.True(sefaz.Falhando);
        Assert.Equal(ProblemaSefaz.CertificadoVencido, sefaz.Problema);
        Assert.Contains("venceu em 31/10/2026", sefaz.ProblemaMensagem);
        Aviso aviso = Assert.Single(avisos);
        Assert.Equal("Busca na SEFAZ parada: Loja Centro", aviso.Titulo);
        Assert.Contains("Envie o certificado novo em Empresas", aviso.Mensagem);
        Assert.Equal("/pages/empresas", aviso.Link);
        Assert.Equal(loja.Id, aviso.EmpresaId);
        Assert.True(saude.Redes.Single().Atencao);
    }

    [Fact]
    public async Task Sem_UF_aparece_na_saude_e_abre_aviso()
    {
        Loja(uf: null);

        SaudeDto saude = await SaudeAsync();
        List<Aviso> avisos = await AvisosSefazAsync();

        Assert.Equal(ProblemaSefaz.SemUf, saude.Redes.Single().Empresas.Single().Sefaz.Problema);
        Assert.Contains("Falta a UF", Assert.Single(avisos).Mensagem);
    }

    [Fact]
    public async Task Pausa_656_da_SEFAZ_abre_aviso_e_some_quando_a_busca_volta()
    {
        Loja();
        RetornoSefaz consumoIndevido = SefazDeTeste.Retorno("656", "Rejeicao: Consumo Indevido");
        _sefaz.ResponderDistribuicao(Cnpj, consumoIndevido);
        await Busca().ExecutarAsync(CancellationToken.None);

        Assert.Equal(ProblemaSefaz.Pausada, _db.Empresas.Single().SefazProblema);
        Assert.Contains("consumo indevido", Assert.Single(await AvisosSefazAsync()).Mensagem);

        _relogio.Agora = _relogio.Agora.AddMinutes(61);
        RetornoSefaz nada = SefazDeTeste.Retorno("137", "Nenhum documento localizado");
        _sefaz.ResponderDistribuicao(Cnpj, nada);
        await Busca().ExecutarAsync(CancellationToken.None);

        Assert.Null(_db.Empresas.Single().SefazProblema);
        Assert.Empty(await AvisosSefazAsync());
    }

    [Fact]
    public async Task Consulta_recusada_abre_aviso_e_falta_de_conexao_nao()
    {
        Loja();
        _sefaz.ResponderDistribuicao(Cnpj, SefazDeTeste.Retorno("215", "Rejeicao: Falha no schema XML"));
        await Busca().ExecutarAsync(CancellationToken.None);
        Assert.Equal(ProblemaSefaz.Recusada, _db.Empresas.Single().SefazProblema);
        Assert.Single(await AvisosSefazAsync());

        _relogio.Agora = _relogio.Agora.AddMinutes(61);
        _sefaz.FalharConexao = true;
        await Busca().ExecutarAsync(CancellationToken.None);
        Assert.Equal(ProblemaSefaz.SemConexao, _db.Empresas.Single().SefazProblema);
        Assert.Empty(await AvisosSefazAsync());
    }

    [Fact]
    public async Task Empresa_sem_certificado_nao_gera_aviso_porque_o_certificado_e_opcional()
    {
        Loja(certificado: false);

        SaudeDto saude = await SaudeAsync();

        SaudeSefazDto sefaz = saude.Redes.Single().Empresas.Single().Sefaz;
        Assert.Equal("Nenhum", sefaz.Certificado);
        Assert.False(sefaz.Falhando);
        Assert.Empty(await AvisosSefazAsync());
    }

    [Fact]
    public async Task Saude_mostra_a_caixa_do_Previsio_e_o_endereco_da_rede()
    {
        Loja();
        var controle = new CaixaPrevisio();
        controle.UltimaConexaoEm = new DateTime(2026, 11, 11, 11, 50, 0, DateTimeKind.Utc);
        controle.EmailsSemCodigo = 2;
        _db.CaixasPrevisio.Add(controle);
        _db.SaveChanges();
        var caixa = new CaixaPrevisioOptions();
        caixa.Endereco = "notas@previsio.softioconsultoria.com.br";
        caixa.Host = "imap.softio.com.br";
        caixa.Usuario = "notas@previsio.softioconsultoria.com.br";

        SaudeDto saude = await SaudeAsync(caixa);

        Assert.True(saude.CaixaPrevisio.Configurada);
        Assert.False(saude.CaixaPrevisio.Falhando);
        Assert.Equal(2, saude.CaixaPrevisio.EmailsSemCodigo);
        Assert.Equal(controle.UltimaConexaoEm, saude.CaixaPrevisio.UltimaLeituraEm);
        Assert.Equal("notas+aaaaaaaaaa@previsio.softioconsultoria.com.br", saude.Redes.Single().EnderecoNotas);
        // A rede não tem caixa legada
        Assert.Null(saude.Redes.Single().Caixa);
    }
}
