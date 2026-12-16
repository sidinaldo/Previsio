using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.BuscaSefaz;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Core.Entidades;
using Previsio.Core.NFe;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Previsio.Tests.Core.Sefaz;
using Xunit;

namespace Previsio.Tests.Aplicacao.Onboarding;

/// <summary>
/// Cadastro sem IMAP: a rede só com o nome (ganha o endereço de encaminhamento) e a empresa só com
/// CNPJ e certificado A1; a busca na SEFAZ já liga e as notas começam a chegar por ela.
/// </summary>
public class CadastroSemImapTests
{
    private const string Cnpj = "11222333000262";
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly SefazDeTeste _sefaz = new SefazDeTeste();

    private static CaixaPrevisioOptions Caixa()
    {
        var opcoes = new CaixaPrevisioOptions();
        opcoes.Endereco = "notas@previsio.softioconsultoria.com.br";
        opcoes.Host = "imap.softio.com.br";
        opcoes.Usuario = "notas@previsio.softioconsultoria.com.br";
        return opcoes;
    }

    private ClientesService Clientes()
    {
        return new ClientesService(new Repositorio<Cliente>(_db), new Repositorio<Empresa>(_db), _protetor, null,
            ServicosDeTeste.ConfiguracaoCaixaPrevisio(_db, _protetor, Caixa()));
    }

    private BuscaCompletaSefazService Sefaz()
    {
        return new BuscaCompletaSefazService(
            new Repositorio<Cliente>(_db), new Repositorio<Empresa>(_db), new Repositorio<NotaFiscal>(_db), _sefaz,
            ServicosDeTeste.Certificados(_db, _protetor), ServicosDeTeste.RegistroNotaService(_db), new LeitorNFe(), _relogio,
            Options.Create(new BuscaSefazOptions()), NullLogger<BuscaCompletaSefazService>.Instance);
    }

    private async Task<(ClienteDto Rede, EmpresaDto Empresa)> CadastrarAsync()
    {
        var rede = new NovoClienteDto();
        rede.Nome = "Rede Alfa";
        Resultado<ClienteDto> criada = await Clientes().CriarAsync(rede, CancellationToken.None);
        Assert.True(criada.Sucesso, criada.Mensagem);

        var empresa = new NovaEmpresaDto();
        empresa.Nome = "Loja Centro";
        empresa.Cnpj = Cnpj;
        Resultado<EmpresaDto> loja = await ServicosDeTeste.Empresas(_db, _protetor).CriarAsync(criada.Valor!.Id, empresa, CancellationToken.None);
        Assert.True(loja.Sucesso, loja.Mensagem);
        Resultado<EmpresaDto> certificado = await ServicosDeTeste.Certificados(_db, _protetor).SalvarAsync(
            loja.Valor!.Id, CertificadoDeTeste.Pfx(Cnpj), CertificadoDeTeste.Senha, "MG", CancellationToken.None);
        Assert.True(certificado.Sucesso, certificado.Mensagem);
        return (criada.Valor, certificado.Valor!);
    }

    [Fact]
    public async Task Rede_e_cadastrada_so_com_o_nome_e_ganha_o_endereco_de_encaminhamento()
    {
        var dados = new NovoClienteDto();
        dados.Nome = "Rede Alfa";

        Resultado<ClienteDto> criada = await Clientes().CriarAsync(dados, CancellationToken.None);

        Assert.True(criada.Sucesso);
        Cliente rede = _db.Clientes.Single();
        Assert.Equal("", rede.ImapHost);
        Assert.Equal("", rede.ImapUsuario);
        Assert.True(CodigoEncaminhamento.Valido(rede.CodigoEncaminhamento));
        Assert.Equal("notas+" + rede.CodigoEncaminhamento + "@previsio.softioconsultoria.com.br", criada.Valor!.EnderecoNotas);
        // Sem caixa legada, a leitura por IMAP não tem nada para abrir nesta rede
        Assert.Empty(CaixasDeEmail.Montar(rede));
    }

    [Fact]
    public async Task Cada_rede_tem_o_proprio_codigo()
    {
        var dados = new NovoClienteDto();
        dados.Nome = "Rede A";
        await Clientes().CriarAsync(dados, CancellationToken.None);
        dados.Nome = "Rede B";
        await Clientes().CriarAsync(dados, CancellationToken.None);

        Assert.Equal(2, _db.Clientes.Select(c => c.CodigoEncaminhamento).Distinct().Count());
    }

    [Fact]
    public async Task Empresa_com_CNPJ_e_certificado_ja_fica_com_a_busca_na_SEFAZ_ligada()
    {
        var (_, empresa) = await CadastrarAsync();

        Empresa gravada = _db.Empresas.Single();
        Assert.True(gravada.SefazBuscaAtiva);
        Assert.True(gravada.TemCertificado);
        Assert.Equal("MG", gravada.Uf);
        Assert.False(gravada.TemEmailProprio);
        Assert.True(empresa.CertificadoCadastrado);
    }

    [Fact]
    public async Task As_notas_comecam_a_chegar_pela_SEFAZ_a_partir_da_primeira_busca()
    {
        await CadastrarAsync();
        // Primeira busca: pula o histórico e guarda o NSU mais novo
        RetornoSefaz inicio = SefazDeTeste.Retorno("137", "Nenhum documento localizado");
        inicio.UltimoNsu = "000000000000500";
        inicio.MaximoNsu = "000000000000500";
        _sefaz.ResponderDistribuicao(Cnpj, inicio);
        await Sefaz().ExecutarAsync(CancellationToken.None);
        Empresa empresa = _db.Empresas.Single();
        Assert.Equal("000000000000500", empresa.SefazUltimoNsu);
        Assert.Contains("a partir de agora", empresa.SefazSituacao);
        Assert.Empty(_db.NotasFiscais);

        // Uma hora depois (mínimo de 60 min por empresa), a nota nova chega sozinha
        _relogio.Agora = _relogio.Agora.AddMinutes(61);
        RetornoSefaz novidade = SefazDeTeste.Retorno("138", "Documento localizado");
        novidade.UltimoNsu = "000000000000501";
        novidade.MaximoNsu = "000000000000501";
        string xml = File.ReadAllText(ChaveETextoPdfTests.Exemplo("nfe-92001.xml"));
        novidade.Documentos.Add(new DocumentoDistribuido { Nsu = "000000000000501", Schema = "procNFe_v4.00.xsd", Xml = xml });
        _sefaz.ResponderDistribuicao(Cnpj, novidade);
        await Sefaz().ExecutarAsync(CancellationToken.None);

        NotaFiscal nota = _db.NotasFiscais.Single();
        Assert.Equal(empresa.Id, nota.EmpresaId);
        Assert.Equal(StatusNota.Recebida, nota.Status);
        Assert.Null(_db.Empresas.Single().SefazProblema);
    }

    [Fact]
    public async Task Caixa_legada_pela_metade_e_recusada_e_a_completa_continua_valendo()
    {
        var soServidor = new NovoClienteDto();
        soServidor.Nome = "Rede Beta";
        soServidor.ImapHost = "imap.gmail.com";
        Resultado<ClienteDto> recusada = await Clientes().CriarAsync(soServidor, CancellationToken.None);
        Assert.False(recusada.Sucesso);
        Assert.Contains("legado", recusada.Mensagem);

        var legado = new NovoClienteDto();
        legado.Nome = "Rede Gama";
        legado.ImapHost = "imap.gmail.com";
        legado.ImapUsuario = "notas@gama.com.br";
        legado.ImapSenha = "senha-de-app";
        Resultado<ClienteDto> criada = await Clientes().CriarAsync(legado, CancellationToken.None);
        Assert.True(criada.Sucesso, criada.Mensagem);
        Assert.Equal("notas@gama.com.br", criada.Valor!.ImapUsuario);
        Assert.NotNull(criada.Valor.EnderecoNotas);

        // Tirar a caixa legada (os dois em branco) é permitido; só o e-mail em branco não
        var soSemEmail = new AlteracaoClienteDto();
        soSemEmail.ImapUsuario = "";
        Resultado<ClienteDto> incompleta = await Clientes().AlterarAsync(criada.Valor.Id, soSemEmail, CancellationToken.None);
        Assert.False(incompleta.Sucesso);

        var semCaixa = new AlteracaoClienteDto();
        semCaixa.ImapHost = "";
        semCaixa.ImapUsuario = "";
        Resultado<ClienteDto> semLegado = await Clientes().AlterarAsync(criada.Valor.Id, semCaixa, CancellationToken.None);
        Assert.True(semLegado.Sucesso, semLegado.Mensagem);
        Assert.Equal("", semLegado.Valor!.ImapUsuario);
    }
}
