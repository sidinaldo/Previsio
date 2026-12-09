using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.BuscaSefaz;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Core.Entidades;
using Previsio.Core.NFe;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Tests.Apoio;
using Previsio.Tests.Core.Sefaz;
using Xunit;

namespace Previsio.Tests.Aplicacao.LeituraEmail;

/// <summary>
/// A mesma NF-e pelas três vias (SEFAZ, encaminhamento para a caixa do Previsio e caixa legada por IMAP):
/// todas passam pela chave de acesso única da rede, a segunda e a terceira só contam como duplicadas,
/// e nenhuma cria outra nota (logo, nenhuma outra conta no Bling).
/// </summary>
public class DedupEntreViasTests : IDisposable
{
    private const string Codigo = "aaaaaaaaaa";
    private const string Chave = "31261171295348000100550040000920011289748350";
    private readonly CenarioEncaminhamento _cenario = new CenarioEncaminhamento();
    private readonly SefazDeTeste _sefaz = new SefazDeTeste();
    private readonly Cliente _rede;
    private readonly int _lojaId;

    public DedupEntreViasTests()
    {
        _rede = _cenario.Rede("Alfa", Codigo);
        using PrevisioDbContext db = _cenario.Sistema();
        Cliente rede = db.Clientes.Single();
        // Caixa legada por IMAP, de quem já tinha configurado
        rede.ImapHost = "imap.gmail.com";
        rede.ImapUsuario = "notas@alfa.com.br";
        rede.ImapSenhaProtegida = _cenario.Protetor.Proteger("senha-app");
        rede.ImapUidValidity = 7;
        rede.ImapUltimoUid = 10;
        Empresa loja = db.Empresas.Single();
        loja.SefazUltimoNsu = "000000000000100";
        db.SaveChanges();
        _lojaId = loja.Id;
        Resultado<EmpresaDto> certificado = ServicosDeTeste.Certificados(db, _cenario.Protetor).SalvarAsync(
            loja.Id, CertificadoDeTeste.Pfx(CenarioEncaminhamento.CnpjLoja), CertificadoDeTeste.Senha, "RN", CancellationToken.None).Result;
        Assert.True(certificado.Sucesso, certificado.Mensagem);
    }

    // Cada via roda como em produção: no escopo da rede
    private PrevisioDbContext NaRede(out EscopoDados escopo)
    {
        escopo = EscopoDados.SemUsuario();
        escopo.UsarRede(_rede.Id);
        return BancoComFiltro.Criar(escopo, _cenario.Banco);
    }

    private async Task PelaSefazAsync()
    {
        _sefaz.ResponderDistribuicao(CenarioEncaminhamento.CnpjLoja, Lote());
        using PrevisioDbContext db = NaRede(out _);
        var servico = new BuscaCompletaSefazService(
            new Repositorio<Cliente>(db),
            new Repositorio<Empresa>(db),
            new Repositorio<NotaFiscal>(db),
            _sefaz,
            ServicosDeTeste.Certificados(db, _cenario.Protetor),
            ServicosDeTeste.RegistroNotaService(db),
            new LeitorNFe(),
            _cenario.Relogio,
            Options.Create(new BuscaSefazOptions()),
            NullLogger<BuscaCompletaSefazService>.Instance);
        await servico.ExecutarAsync(CancellationToken.None);
    }

    private async Task<ContagemEmail> PeloEncaminhamentoAsync(long uid)
    {
        _cenario.Caixa.Emails[uid] = CenarioEncaminhamento.Email(uid, "notas+" + Codigo + "@previsio.softioconsultoria.com.br");
        using PrevisioDbContext db = NaRede(out _);
        // O mesmo caminho que a caixa do Previsio usa para cada e-mail
        ContagemEmail contagem = await ServicosDeTeste.LeituraEmailService(db, _cenario.Caixa, _cenario.Protetor)
            .ProcessarEncaminhadoAsync(_rede.Id, _cenario.Caixa.Emails[uid], "notas+" + Codigo + "@previsio.softioconsultoria.com.br", CancellationToken.None);
        return contagem;
    }

    private async Task PeloImapLegadoAsync(long uid)
    {
        _cenario.Caixa.Emails[uid] = CenarioEncaminhamento.Email(uid, "notas@alfa.com.br");
        using PrevisioDbContext db = NaRede(out _);
        Cliente rede = db.Clientes.Single();
        db.Entry(rede).Collection(c => c.Empresas).Load();
        await ServicosDeTeste.LeituraEmailService(db, _cenario.Caixa, _cenario.Protetor)
            .LerCaixaAsync(new CaixaParaLer(rede, null), CancellationToken.None);
    }

    private static RetornoSefaz Lote()
    {
        RetornoSefaz retorno = SefazDeTeste.Retorno("138", "Documento localizado");
        retorno.UltimoNsu = "000000000000101";
        retorno.MaximoNsu = "000000000000101";
        string xml = File.ReadAllText(ChaveETextoPdfTests.Exemplo("nfe-92001.xml"));
        retorno.Documentos.Add(new DocumentoDistribuido { Nsu = "000000000000101", Schema = "procNFe_v4.00.xsd", Xml = xml });
        return retorno;
    }

    private List<NotaFiscal> Notas()
    {
        using PrevisioDbContext db = _cenario.Sistema();
        return db.NotasFiscais.ToList();
    }

    [Fact]
    public async Task Sefaz_depois_encaminhamento_depois_imap_legado_fica_uma_nota_so()
    {
        await PelaSefazAsync();
        Assert.Single(Notas());

        ContagemEmail encaminhado = await PeloEncaminhamentoAsync(11);
        await PeloImapLegadoAsync(12);

        NotaFiscal nota = Assert.Single(Notas());
        Assert.Equal(Chave, nota.ChaveAcesso);
        Assert.Equal(_lojaId, nota.EmpresaId);
        Assert.Equal(0, encaminhado.Registradas);
        Assert.Equal(1, encaminhado.Duplicadas);
    }

    [Fact]
    public async Task Encaminhamento_primeiro_e_a_sefaz_depois_nao_duplica()
    {
        ContagemEmail encaminhado = await PeloEncaminhamentoAsync(11);
        Assert.Equal(1, encaminhado.Registradas);

        await PelaSefazAsync();

        Assert.Single(Notas());
    }

    [Fact]
    public async Task Imap_legado_primeiro_e_o_encaminhamento_depois_nao_duplica()
    {
        await PeloImapLegadoAsync(11);
        ContagemEmail encaminhado = await PeloEncaminhamentoAsync(12);

        Assert.Single(Notas());
        Assert.Equal(1, encaminhado.Duplicadas);
    }

    [Fact]
    public async Task Nota_ja_lancada_no_Bling_nao_volta_para_a_fila_quando_chega_por_outra_via()
    {
        await PelaSefazAsync();
        using (PrevisioDbContext db = _cenario.Sistema())
        {
            NotaFiscal nota = db.NotasFiscais.Single();
            nota.Status = StatusNota.Lancada;
            db.SaveChanges();
        }

        await PeloEncaminhamentoAsync(11);
        await PeloImapLegadoAsync(12);

        NotaFiscal depois = Assert.Single(Notas());
        Assert.Equal(StatusNota.Lancada, depois.Status);
    }

    [Fact]
    public async Task Pela_caixa_do_Previsio_completa_a_nota_que_a_sefaz_ja_trouxe_conta_como_duplicada()
    {
        await PelaSefazAsync();
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, "notas+" + Codigo + "@previsio.softioconsultoria.com.br");

        await _cenario.LerAsync();

        Assert.Single(Notas());
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Equal(11, db.CaixasPrevisio.Single().UltimoUid);
        Assert.Equal(0, db.CaixasPrevisio.Single().EmailsSemCodigo);
    }

    public void Dispose()
    {
        _cenario.Dispose();
    }
}
