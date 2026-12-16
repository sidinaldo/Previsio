using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.LeituraEmail;

/// <summary>
/// Caixa única do Previsio: o e-mail encaminhado vira nota na rede do código, sem nenhuma credencial
/// do cliente; sem código válido ou de rede parada, não vira nota e entra na contagem da Saúde.
/// </summary>
public class CaixaPrevisioServiceTests : IDisposable
{
    private const string CodigoA = "aaaaaaaaaa";
    private const string CodigoB = "bbbbbbbbbb";
    private readonly CenarioEncaminhamento _cenario = new CenarioEncaminhamento();

    private static string Para(string codigo)
    {
        return "notas+" + codigo + "@previsio.softioconsultoria.com.br";
    }

    private CaixaPrevisio Controle()
    {
        using PrevisioDbContext db = _cenario.Sistema();
        return db.CaixasPrevisio.Single();
    }

    [Fact]
    public async Task Encaminhado_vira_nota_da_rede_do_codigo_sem_credencial_do_cliente()
    {
        Cliente rede = _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        using PrevisioDbContext db = _cenario.Sistema();
        NotaFiscal nota = db.NotasFiscais.Single();
        Assert.Equal(rede.Id, nota.ClienteId);
        Assert.Equal(db.Empresas.Single(e => e.ClienteId == rede.Id).Id, nota.EmpresaId);
        Assert.Equal(StatusNota.Recebida, nota.Status);
        Assert.Equal(11, db.CaixasPrevisio.Single().UltimoUid);
        // Só o servidor e a senha da Soft.IO; a rede não tem caixa configurada
        Assert.Contains("conectar imap.softio.com.br:993", _cenario.Caixa.Pedidos);
        Assert.Contains("entrar " + CenarioEncaminhamento.Endereco + " senha-da-soft-io", _cenario.Caixa.Pedidos);
        Assert.Equal("", db.Clientes.Single().ImapHost);
    }

    [Fact]
    public async Task Fornecedor_que_manda_direto_para_o_endereco_tambem_entra()
    {
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA), entrega: false);

        await _cenario.LerAsync();

        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Single(db.NotasFiscais);
    }

    [Fact]
    public async Task Mesmo_CNPJ_em_duas_redes_a_nota_vai_so_para_a_rede_do_codigo()
    {
        _cenario.Rede("Alfa", CodigoA);
        Cliente redeB = _cenario.Rede("Beta", CodigoB);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoB));

        await _cenario.LerAsync();

        using PrevisioDbContext db = _cenario.Sistema();
        NotaFiscal nota = db.NotasFiscais.Single();
        Assert.Equal(redeB.Id, nota.ClienteId);
    }

    [Theory]
    [InlineData("notas@previsio.softioconsultoria.com.br")]
    [InlineData("notas+zzzzzzzzzz@previsio.softioconsultoria.com.br")]
    [InlineData("notas+aaaaaaaaaa@outro.com.br")]
    public async Task Sem_codigo_valido_nao_vira_nota_e_conta_na_saude(string destinatario)
    {
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, destinatario);

        await _cenario.LerAsync();

        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
        Assert.Empty(db.EmailsIgnorados);
        CaixaPrevisio controle = db.CaixasPrevisio.Single();
        Assert.Equal(1, controle.EmailsSemCodigo);
        Assert.NotNull(controle.UltimoSemCodigoEm);
        Assert.Equal(11, controle.UltimoUid);
    }

    [Fact]
    public async Task Rede_parada_nao_recebe_e_conta_na_saude()
    {
        Cliente rede = _cenario.Rede("Alfa", CodigoA);
        using (PrevisioDbContext db = _cenario.Sistema())
        {
            Cliente gravada = db.Clientes.Single(c => c.Id == rede.Id);
            gravada.Ativo = false;
            db.SaveChanges();
        }
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        using PrevisioDbContext conferir = _cenario.Sistema();
        Assert.Empty(conferir.NotasFiscais);
        Assert.Equal(1, conferir.CaixasPrevisio.Single().EmailsRedeParada);
    }

    [Fact]
    public async Task Falha_ao_entrar_fica_registrada_e_nao_quebra_o_job()
    {
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.ErroAoEntrar = new InvalidOperationException("senha recusada");

        await _cenario.LerAsync();

        CaixaPrevisio controle = Controle();
        Assert.NotNull(controle.UltimaFalhaConexaoEm);
        Assert.Contains("senha recusada", controle.UltimoErroConexao);
        Assert.Null(controle.UltimaConexaoEm);
    }

    [Fact]
    public async Task Email_que_falha_tres_vezes_e_pulado_para_nao_travar_os_seguintes()
    {
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));
        _cenario.Caixa.UidsComErro.Add(11);

        await _cenario.LerAsync();
        await _cenario.LerAsync();
        Assert.Null(Controle().UltimoUid);
        await _cenario.LerAsync();

        Assert.Equal(11, Controle().UltimoUid);
        Assert.Equal(0, Controle().TentativasUidComFalha);
    }

    [Fact]
    public async Task Sem_a_caixa_configurada_nada_e_lido()
    {
        _cenario.Opcoes.Host = "";
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        Assert.Empty(_cenario.Caixa.Pedidos);
    }

    private static DadosCaixaPrevisioDto GmailDeTeste()
    {
        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = "teste.previsio@gmail.com";
        dados.Host = "imap.gmail.com";
        dados.Porta = 993;
        dados.Ssl = true;
        dados.Usuario = "teste.previsio@gmail.com";
        dados.Senha = "senha-de-app";
        return dados;
    }

    [Fact]
    public async Task Servidor_salvo_na_tela_substitui_o_da_configuracao()
    {
        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await _cenario.SalvarTelaAsync(GmailDeTeste());
        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Cliente rede = _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, "teste.previsio+" + CodigoA + "@gmail.com");

        await _cenario.LerAsync();

        Assert.Contains("conectar imap.gmail.com:993", _cenario.Caixa.Pedidos);
        Assert.Contains("entrar teste.previsio@gmail.com senha-de-app", _cenario.Caixa.Pedidos);
        Assert.DoesNotContain(_cenario.Caixa.Pedidos, p => p.Contains("softio"));
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Equal(rede.Id, db.NotasFiscais.Single().ClienteId);
    }

    [Fact]
    public async Task Endereco_antigo_da_configuracao_nao_vale_depois_de_salvar_outro_na_tela()
    {
        await _cenario.SalvarTelaAsync(GmailDeTeste());
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
        Assert.Equal(1, db.CaixasPrevisio.Single().EmailsSemCodigo);
    }

    [Fact]
    public async Task Desligada_na_tela_nao_le_nem_com_a_configuracao_do_servidor()
    {
        Resultado<CaixaPrevisioConfiguracaoDto> desligada = await _cenario.SalvarTelaAsync(new DadosCaixaPrevisioDto());
        Assert.True(desligada.Sucesso, desligada.Mensagem);
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        Assert.Empty(_cenario.Caixa.Pedidos);
    }

    public void Dispose()
    {
        _cenario.Dispose();
    }
}
