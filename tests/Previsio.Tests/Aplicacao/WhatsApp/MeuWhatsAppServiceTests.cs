using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.WhatsApp;
using Previsio.Core.Entidades;
using Previsio.Core.WhatsApp;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.WhatsApp;

public class MeuWhatsAppServiceTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();

    private async Task<Usuario> Cadastrar()
    {
        var usuario = new Usuario { Nome = "Ana", Email = "ana@rede.com", SenhaHash = "x", ClienteId = 1 };
        _db.Usuarios.Add(usuario);
        await _db.SaveChangesAsync();
        return usuario;
    }

    [Fact]
    public async Task Guarda_o_numero_normalizado_e_a_data_do_consentimento()
    {
        Usuario ana = await Cadastrar();

        Resultado<MeuWhatsAppDto> resposta = await ServicosDeTeste.MeuWhatsAppService(_db, _relogio)
            .AlterarAsync(ana.Id, new MeuWhatsAppDto { Telefone = "(84) 99999-0000", OptIn = true }, CancellationToken.None);

        Assert.Equal("5584999990000", resposta.Valor!.Telefone);
        Assert.True(resposta.Valor.OptIn);
        Assert.Equal(_relogio.Agora.UtcDateTime, resposta.Valor.OptInEm);
        Assert.True(resposta.Valor.RecebeAlertasDaRede);
    }

    [Fact]
    public async Task Sem_numero_nao_aceita_consentimento_e_numero_invalido_e_recusado()
    {
        Usuario ana = await Cadastrar();
        MeuWhatsAppService servico = ServicosDeTeste.MeuWhatsAppService(_db, _relogio);

        Resultado<MeuWhatsAppDto> semNumero = await servico.AlterarAsync(ana.Id, new MeuWhatsAppDto { OptIn = true }, CancellationToken.None);
        Resultado<MeuWhatsAppDto> invalido = await servico.AlterarAsync(ana.Id, new MeuWhatsAppDto { Telefone = "1234", OptIn = true }, CancellationToken.None);

        Assert.Equal(MeuWhatsAppService.MensagemOptInSemTelefone, semNumero.Mensagem);
        Assert.Equal(TelefoneWhatsApp.MensagemInvalido, invalido.Mensagem);
        Assert.False(_db.Usuarios.Single().WhatsAppOptIn);
    }

    [Fact]
    public async Task Retirar_o_consentimento_para_os_envios()
    {
        Usuario ana = await Cadastrar();
        MeuWhatsAppService servico = ServicosDeTeste.MeuWhatsAppService(_db, _relogio);
        await servico.AlterarAsync(ana.Id, new MeuWhatsAppDto { Telefone = "84999990000", OptIn = true }, CancellationToken.None);

        Resultado<MeuWhatsAppDto> resposta = await servico.AlterarAsync(ana.Id, new MeuWhatsAppDto { Telefone = "84999990000", OptIn = false }, CancellationToken.None);

        Assert.False(resposta.Valor!.OptIn);
        Assert.Null(resposta.Valor.OptInEm);
        Assert.Equal("5584999990000", resposta.Valor.Telefone);
    }

    [Theory]
    [InlineData("84999990000", "5584999990000")]
    [InlineData("+55 (84) 99999-0000", "5584999990000")]
    [InlineData("8433330000", "558433330000")]
    [InlineData("5511987654321", "5511987654321")]
    [InlineData("0849999900", null)]
    [InlineData("999990000", null)]
    [InlineData("1584999990000", null)]
    public void Normaliza_telefone(string texto, string? esperado)
    {
        Assert.Equal(esperado, TelefoneWhatsApp.Normalizar(texto));
    }

    [Fact]
    public void Antecedencia_avisa_n_dias_antes_amanha_e_hoje()
    {
        Assert.Equal(new[] { 0, 1 }, AntecedenciaWhatsApp.DiasAvisados(1));
        Assert.Equal(new[] { 0, 1, 3 }, AntecedenciaWhatsApp.DiasAvisados(3));
        Assert.Equal(new[] { 0, 1, 7 }, AntecedenciaWhatsApp.DiasAvisados(7));
        Assert.False(AntecedenciaWhatsApp.Valida(2));
    }
}
