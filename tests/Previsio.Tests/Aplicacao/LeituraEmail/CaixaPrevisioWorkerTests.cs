using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.LeituraEmail;

/// <summary>
/// Caixa do Previsio pelo Email Worker do Cloudflare: o e-mail entregue na API vai para a rede do código no
/// destinatário do envelope, pelo mesmo caminho da leitura IMAP, e o job não lê IMAP sem servidor.
/// </summary>
public class CaixaPrevisioWorkerTests : IDisposable
{
    private const string CodigoA = "aaaaaaaaaa";
    private const string CodigoB = "bbbbbbbbbb";
    private const string Token = "0123456789abcdef0123456789abcdef0123456789abcdef";
    private readonly CenarioEncaminhamento _cenario = new CenarioEncaminhamento();

    private static string Para(string codigo)
    {
        return "notas+" + codigo + "@previsio.softioconsultoria.com.br";
    }

    // Encaminhamento automático de um provedor que não grava o destino em nenhum cabeçalho: só o envelope sabe
    private static EmailRecebido SoComOParaOriginal()
    {
        EmailRecebido email = CenarioEncaminhamento.Email(0, "compras@cliente.com.br", entrega: false);
        return email;
    }

    private async Task SoWorkerAsync()
    {
        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = CenarioEncaminhamento.Endereco;
        dados.TokenEntrada = Token;
        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await _cenario.SalvarTelaAsync(dados);
        Assert.True(salvo.Sucesso, salvo.Mensagem);
    }

    [Fact]
    public async Task Entregue_pelo_worker_vira_nota_da_rede_do_envelope()
    {
        await SoWorkerAsync();
        Cliente rede = _cenario.Rede("Alfa", CodigoA);

        string resultado = await _cenario.ReceberAsync(SoComOParaOriginal(), Para(CodigoA));

        Assert.Equal(CaixaPrevisioService.ResultadoLido, resultado);
        using PrevisioDbContext db = _cenario.Sistema();
        NotaFiscal nota = db.NotasFiscais.Single();
        Assert.Equal(rede.Id, nota.ClienteId);
        Assert.Equal(StatusNota.Recebida, nota.Status);
        CaixaPrevisio controle = db.CaixasPrevisio.Single();
        Assert.Equal(_cenario.Relogio.Agora.UtcDateTime, controle.UltimaEntradaEm);
        // A entrada pelo Worker não mexe no controle da leitura IMAP
        Assert.Null(controle.UltimoUid);
        Assert.Empty(_cenario.Caixa.Pedidos);
    }

    [Fact]
    public async Task O_envelope_vale_antes_dos_cabecalhos_do_email()
    {
        await SoWorkerAsync();
        Cliente redeA = _cenario.Rede("Alfa", CodigoA);
        _cenario.Rede("Beta", CodigoB);
        // O e-mail original foi mandado para o endereço da rede B, mas o cliente da rede A encaminhou
        EmailRecebido email = CenarioEncaminhamento.Email(0, Para(CodigoB), entrega: false);

        await _cenario.ReceberAsync(email, "<" + Para(CodigoA).ToUpperInvariant() + ">");

        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Equal(redeA.Id, db.NotasFiscais.Single().ClienteId);
    }

    [Fact]
    public async Task Sem_envelope_usa_os_cabecalhos_como_a_leitura_imap()
    {
        await SoWorkerAsync();
        Cliente rede = _cenario.Rede("Alfa", CodigoA);

        string resultado = await _cenario.ReceberAsync(CenarioEncaminhamento.Email(0, Para(CodigoA)), null);

        Assert.Equal(CaixaPrevisioService.ResultadoLido, resultado);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Equal(rede.Id, db.NotasFiscais.Single().ClienteId);
    }

    [Fact]
    public async Task Sem_codigo_valido_conta_na_saude_e_nao_vira_nota()
    {
        await SoWorkerAsync();
        _cenario.Rede("Alfa", CodigoA);

        string resultado = await _cenario.ReceberAsync(SoComOParaOriginal(), "notas@previsio.softioconsultoria.com.br");

        Assert.Equal(CaixaPrevisioService.ResultadoSemCodigo, resultado);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
        CaixaPrevisio controle = db.CaixasPrevisio.Single();
        Assert.Equal(1, controle.EmailsSemCodigo);
        Assert.NotNull(controle.UltimaEntradaEm);
    }

    [Fact]
    public async Task Rede_parada_nao_recebe_pelo_worker()
    {
        await SoWorkerAsync();
        Cliente rede = _cenario.Rede("Alfa", CodigoA);
        using (PrevisioDbContext db = _cenario.Sistema())
        {
            db.Clientes.Single(c => c.Id == rede.Id).Ativo = false;
            db.SaveChanges();
        }

        string resultado = await _cenario.ReceberAsync(SoComOParaOriginal(), Para(CodigoA));

        Assert.Equal(CaixaPrevisioService.ResultadoRedeParada, resultado);
        using PrevisioDbContext conferir = _cenario.Sistema();
        Assert.Empty(conferir.NotasFiscais);
        Assert.Equal(1, conferir.CaixasPrevisio.Single().EmailsRedeParada);
    }

    [Fact]
    public async Task O_mesmo_email_entregue_duas_vezes_nao_duplica_a_nota()
    {
        await SoWorkerAsync();
        _cenario.Rede("Alfa", CodigoA);

        await _cenario.ReceberAsync(SoComOParaOriginal(), Para(CodigoA));
        await _cenario.ReceberAsync(SoComOParaOriginal(), Para(CodigoA));

        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Single(db.NotasFiscais);
    }

    [Fact]
    public async Task Com_a_caixa_desligada_nada_entra()
    {
        _cenario.Opcoes.Endereco = "";
        _cenario.Rede("Alfa", CodigoA);

        string resultado = await _cenario.ReceberAsync(SoComOParaOriginal(), Para(CodigoA));

        Assert.Equal(CaixaPrevisioService.ResultadoDesligada, resultado);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
    }

    [Fact]
    public async Task So_com_o_worker_o_job_nao_conecta_por_imap()
    {
        await SoWorkerAsync();
        _cenario.Rede("Alfa", CodigoA);
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        Assert.Empty(_cenario.Caixa.Pedidos);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Empty(db.NotasFiscais);
    }

    [Fact]
    public async Task Imap_e_worker_juntos_o_job_continua_lendo_a_caixa_reserva()
    {
        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = CenarioEncaminhamento.Endereco;
        dados.Host = "imap.gmail.com";
        dados.Porta = 993;
        dados.Ssl = true;
        dados.Usuario = "reserva.previsio@gmail.com";
        dados.Senha = "senha-de-app";
        dados.TokenEntrada = Token;
        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await _cenario.SalvarTelaAsync(dados);
        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Cliente rede = _cenario.Rede("Alfa", CodigoA);
        // O Worker manda para a reserva com X-Original-To: notas+código@..., lido como cabeçalho de entrega
        _cenario.Caixa.Emails[11] = CenarioEncaminhamento.Email(11, Para(CodigoA));

        await _cenario.LerAsync();

        Assert.Contains("entrar reserva.previsio@gmail.com senha-de-app", _cenario.Caixa.Pedidos);
        using PrevisioDbContext db = _cenario.Sistema();
        Assert.Equal(rede.Id, db.NotasFiscais.Single().ClienteId);
    }

    public void Dispose()
    {
        _cenario.Dispose();
    }
}
