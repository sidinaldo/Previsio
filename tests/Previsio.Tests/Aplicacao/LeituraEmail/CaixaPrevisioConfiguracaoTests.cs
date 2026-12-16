using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.LeituraEmail;

/// <summary>
/// Seção "Entrada de notas" das Configurações do SaaS: o que a tela grava em configuracoes_saas passa a valer
/// no lugar de CaixaPrevisio:* do servidor, a senha entra protegida e nunca volta, e trocar de caixa recomeça a leitura.
/// </summary>
public class CaixaPrevisioConfiguracaoTests : IDisposable
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly ConexaoImapDeTeste _conexao = new ConexaoImapDeTeste();

    private static CaixaPrevisioOptions Servidor()
    {
        var opcoes = new CaixaPrevisioOptions();
        opcoes.Endereco = "notas@previsio.softioconsultoria.com.br";
        opcoes.Host = "imap.softio.com.br";
        opcoes.Usuario = "notas@previsio.softioconsultoria.com.br";
        opcoes.Senha = "senha-do-servidor";
        return opcoes;
    }

    private CaixaPrevisioConfiguracaoService Servico(CaixaPrevisioOptions? servidor = null)
    {
        return ServicosDeTeste.ConfiguracaoCaixaPrevisio(_db, _protetor, servidor, _relogio, _conexao);
    }

    private static DadosCaixaPrevisioDto Gmail(string? senha = "abcd efgh ijkl mnop")
    {
        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = " Teste.Previsio@gmail.com ";
        dados.Host = " imap.gmail.com ";
        dados.Porta = 993;
        dados.Ssl = true;
        dados.Usuario = " teste.previsio@gmail.com ";
        dados.Senha = senha;
        return dados;
    }

    private CaixaPrevisio Linha()
    {
        _db.ChangeTracker.Clear();
        return _db.CaixasPrevisio.Single();
    }

    // Valor gravado pela tela em configuracoes_saas ("" quando a chave não existe)
    private string Gravado(string chave)
    {
        _db.ChangeTracker.Clear();
        ConfiguracaoSaas? linha = _db.ConfiguracoesSaas.SingleOrDefault(c => c.Chave == chave);
        return linha == null ? "" : linha.Valor;
    }

    [Fact]
    public async Task Sem_tela_salva_vale_a_configuracao_do_servidor()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());

        CaixaPrevisioConfiguracaoDto tela = await servico.ObterAsync(CancellationToken.None);
        CaixaPrevisioOptions vigente = await servico.VigenteAsync(CancellationToken.None);

        Assert.Equal(CaixaPrevisioConfiguracaoService.OrigemServidor, tela.Origem);
        Assert.True(tela.Configurada);
        Assert.True(tela.SenhaInformada);
        Assert.Equal("imap.softio.com.br", tela.Host);
        Assert.Equal("notas@previsio.softioconsultoria.com.br", vigente.Endereco);
        // A configuração em vigor nunca leva a senha; só a leitura abre a senha
        Assert.Equal("", vigente.Senha);
        Assert.Equal("senha-do-servidor", await servico.SenhaAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Sem_tela_nem_servidor_a_caixa_fica_desligada()
    {
        CaixaPrevisioConfiguracaoDto tela = await Servico().ObterAsync(CancellationToken.None);

        Assert.Equal(CaixaPrevisioConfiguracaoService.OrigemNenhuma, tela.Origem);
        Assert.False(tela.Configurada);
        Assert.False(tela.SenhaInformada);
    }

    [Fact]
    public async Task Salvar_grava_a_senha_protegida_e_a_tela_passa_a_valer()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(Gmail(), CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(CaixaPrevisioConfiguracaoService.OrigemTela, salvo.Valor!.Origem);
        Assert.Equal("teste.previsio@gmail.com", salvo.Valor.Endereco);
        Assert.Equal("imap.gmail.com", salvo.Valor.Host);
        Assert.True(salvo.Valor.SenhaInformada);
        Assert.Equal(_relogio.Agora.UtcDateTime, salvo.Valor.AlteradaEm);
        Assert.NotEqual("", Gravado(CaixaPrevisioConfiguracaoService.ChaveSenha));
        Assert.DoesNotContain("abcd", Gravado(CaixaPrevisioConfiguracaoService.ChaveSenha));
        Assert.Equal("abcd efgh ijkl mnop", await servico.SenhaAsync(CancellationToken.None));
        CaixaPrevisioOptions vigente = await servico.VigenteAsync(CancellationToken.None);
        Assert.Equal("teste.previsio+k7m2q9xrab@gmail.com", vigente.EnderecoDaRede("k7m2q9xrab"));
    }

    [Fact]
    public async Task Depois_de_salva_desligar_na_tela_vale_mesmo_com_o_servidor_configurado()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());
        await servico.SalvarAsync(Gmail(), CancellationToken.None);

        Resultado<CaixaPrevisioConfiguracaoDto> desligada = await servico.SalvarAsync(new DadosCaixaPrevisioDto(), CancellationToken.None);

        Assert.True(desligada.Sucesso, desligada.Mensagem);
        Assert.Equal(CaixaPrevisioConfiguracaoService.OrigemTela, desligada.Valor!.Origem);
        Assert.False(desligada.Valor.Configurada);
        Assert.False(desligada.Valor.SenhaInformada);
        Assert.False((await servico.VigenteAsync(CancellationToken.None)).Configurada);
        Assert.Equal("", Gravado(CaixaPrevisioConfiguracaoService.ChaveSenha));
    }

    [Fact]
    public async Task Salvar_sem_senha_a_mesma_caixa_do_servidor_leva_a_senha_do_servidor()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());
        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = "notas@previsio.softioconsultoria.com.br";
        dados.Host = "IMAP.softio.com.br";
        dados.Usuario = "notas@previsio.softioconsultoria.com.br";

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(dados, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal("senha-do-servidor", await servico.SenhaAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Trocar_de_caixa_sem_senha_e_recusado()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(Gmail(senha: ""), CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Equal(CaixaPrevisioConfiguracaoService.MensagemSenhaCaixaNova, salvo.Mensagem);
        Assert.Empty(_db.CaixasPrevisio);
    }

    [Fact]
    public async Task Salvar_de_novo_sem_senha_mantem_a_gravada()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(Gmail(), CancellationToken.None);
        DadosCaixaPrevisioDto outraPorta = Gmail(senha: null);
        outraPorta.Porta = 1993;

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(outraPorta, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(1993, salvo.Valor!.Porta);
        Assert.Equal("abcd efgh ijkl mnop", await servico.SenhaAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Trocar_de_caixa_recomeca_a_leitura_e_esquece_o_erro_anterior()
    {
        var controle = new CaixaPrevisio();
        controle.UidValidity = 7;
        controle.UltimoUid = 120;
        controle.UidComFalha = 121;
        controle.TentativasUidComFalha = 2;
        controle.UltimaFalhaConexaoEm = _relogio.Agora.UtcDateTime.AddHours(-1);
        controle.UltimoErroConexao = "Falha ao entrar na caixa do Previsio";
        controle.EmailsSemCodigo = 4;
        _db.CaixasPrevisio.Add(controle);
        await _db.SaveChangesAsync();

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await Servico(Servidor()).SalvarAsync(Gmail(), CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        CaixaPrevisio linha = Linha();
        Assert.Null(linha.UidValidity);
        Assert.Null(linha.UltimoUid);
        Assert.Null(linha.UidComFalha);
        Assert.Equal(0, linha.TentativasUidComFalha);
        Assert.Null(linha.UltimaFalhaConexaoEm);
        Assert.Null(linha.UltimoErroConexao);
        // A contagem do que chegou sem código é histórica: não zera
        Assert.Equal(4, linha.EmailsSemCodigo);
    }

    [Fact]
    public async Task Mudar_so_o_endereco_mantem_onde_a_leitura_parou()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(Gmail(), CancellationToken.None);
        CaixaPrevisio linha = Linha();
        linha.UidValidity = 7;
        linha.UltimoUid = 120;
        _db.Update(linha);
        await _db.SaveChangesAsync();
        DadosCaixaPrevisioDto outroEndereco = Gmail(senha: null);
        outroEndereco.Endereco = "notas.previsio@gmail.com";

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(outroEndereco, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(120, Linha().UltimoUid);
        Assert.Equal(7, Linha().UidValidity);
    }

    [Theory]
    [InlineData("notas+x@gmail.com")]
    [InlineData("notas.gmail.com")]
    [InlineData("notas@gmail")]
    [InlineData("no tas@gmail.com")]
    [InlineData("notas@@gmail.com")]
    public async Task Endereco_invalido_e_recusado(string endereco)
    {
        DadosCaixaPrevisioDto dados = Gmail();
        dados.Endereco = endereco;

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await Servico().SalvarAsync(dados, CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Contains("endereço", salvo.Mensagem);
    }

    [Fact]
    public async Task Servidor_ou_usuario_vazio_com_endereco_preenchido_e_recusado()
    {
        DadosCaixaPrevisioDto semServidor = Gmail();
        semServidor.Host = "";

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await Servico().SalvarAsync(semServidor, CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Contains("servidor IMAP", salvo.Mensagem);
    }

    [Fact]
    public async Task Testar_sem_senha_usa_a_gravada()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(Gmail(), CancellationToken.None);

        Resultado<ResultadoTesteEmailDto> teste = await servico.TestarAsync(Gmail(senha: ""), CancellationToken.None);

        Assert.True(teste.Sucesso, teste.Mensagem);
        Assert.True(teste.Valor!.Conectou);
        Assert.Equal("imap.gmail.com", _conexao.HostRecebido);
        Assert.Equal("abcd efgh ijkl mnop", _conexao.SenhaRecebida);
    }

    [Fact]
    public async Task Testar_outra_caixa_sem_senha_pede_a_senha_sem_conectar()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());

        Resultado<ResultadoTesteEmailDto> teste = await servico.TestarAsync(Gmail(senha: null), CancellationToken.None);

        Assert.False(teste.Sucesso);
        Assert.Equal(CaixaPrevisioConfiguracaoService.MensagemSenhaCaixaNova, teste.Mensagem);
        Assert.Equal(0, _conexao.Chamadas);
    }

    [Fact]
    public async Task Testar_nao_grava_nada()
    {
        Resultado<ResultadoTesteEmailDto> teste = await Servico().TestarAsync(Gmail(), CancellationToken.None);

        Assert.True(teste.Valor!.Conectou);
        Assert.Empty(_db.CaixasPrevisio);
    }

    // ---------- Email Worker (Cloudflare) ----------

    private const string Token = "0123456789abcdef0123456789abcdef0123456789abcdef";

    private static DadosCaixaPrevisioDto SoWorker(string? token = Token)
    {
        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = "notas@previsio.softioconsultoria.com.br";
        dados.TokenEntrada = token;
        return dados;
    }

    [Fact]
    public async Task So_com_o_token_do_worker_a_caixa_liga_sem_leitura_imap()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(SoWorker(), CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.True(salvo.Valor!.Configurada);
        Assert.False(salvo.Valor.LeImap);
        Assert.True(salvo.Valor.TokenEntradaInformado);
        Assert.False(salvo.Valor.SenhaInformada);
        Assert.NotEqual("", Gravado(CaixaPrevisioConfiguracaoService.ChaveTokenEntrada));
        Assert.DoesNotContain(Token, Gravado(CaixaPrevisioConfiguracaoService.ChaveTokenEntrada));
        Assert.Equal("", Gravado(CaixaPrevisioConfiguracaoService.ChaveHost));
        Assert.Equal("", Gravado(CaixaPrevisioConfiguracaoService.ChaveSenha));
        CaixaPrevisioOptions vigente = await servico.VigenteAsync(CancellationToken.None);
        Assert.True(vigente.Configurada);
        Assert.False(vigente.LeImap);
        Assert.Equal("notas+k7m2q9xrab@previsio.softioconsultoria.com.br", vigente.EnderecoDaRede("k7m2q9xrab"));
    }

    [Fact]
    public async Task Sem_imap_e_sem_token_e_recusado()
    {
        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await Servico().SalvarAsync(SoWorker(token: null), CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Equal(CaixaPrevisioConfiguracaoService.MensagemSemEntrada, salvo.Mensagem);
        Assert.Empty(_db.CaixasPrevisio);
    }

    [Theory]
    [InlineData("curto-demais")]
    [InlineData("0123456789abcdef0123456789abcdef 0123")]
    [InlineData("0123456789abcdef0123456789abcdef+0123")]
    public async Task Token_invalido_e_recusado(string token)
    {
        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await Servico().SalvarAsync(SoWorker(token), CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Equal(CaixaPrevisioConfiguracaoService.MensagemTokenInvalido, salvo.Mensagem);
    }

    [Fact]
    public async Task Salvar_de_novo_sem_token_mantem_o_gravado_e_remover_apaga()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(Gmail(), CancellationToken.None);
        DadosCaixaPrevisioDto comToken = Gmail(senha: "");
        comToken.TokenEntrada = Token;
        await servico.SalvarAsync(comToken, CancellationToken.None);

        Resultado<CaixaPrevisioConfiguracaoDto> mantido = await servico.SalvarAsync(Gmail(senha: ""), CancellationToken.None);
        Assert.True(mantido.Valor!.TokenEntradaInformado);
        Assert.True(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));

        DadosCaixaPrevisioDto remover = Gmail(senha: "");
        remover.RemoverTokenEntrada = true;
        Resultado<CaixaPrevisioConfiguracaoDto> removido = await servico.SalvarAsync(remover, CancellationToken.None);

        Assert.True(removido.Sucesso, removido.Mensagem);
        Assert.False(removido.Valor!.TokenEntradaInformado);
        Assert.True(removido.Valor.LeImap);
        Assert.False(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
    }

    [Fact]
    public async Task Remover_o_token_sem_imap_e_recusado()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(SoWorker(), CancellationToken.None);
        DadosCaixaPrevisioDto remover = SoWorker(token: null);
        remover.RemoverTokenEntrada = true;

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(remover, CancellationToken.None);

        Assert.False(salvo.Sucesso);
        Assert.Equal(CaixaPrevisioConfiguracaoService.MensagemSemEntrada, salvo.Mensagem);
        Assert.True(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
    }

    [Fact]
    public async Task Desligar_apaga_o_token()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(SoWorker(), CancellationToken.None);

        Resultado<CaixaPrevisioConfiguracaoDto> desligada = await servico.SalvarAsync(new DadosCaixaPrevisioDto(), CancellationToken.None);

        Assert.True(desligada.Sucesso, desligada.Mensagem);
        Assert.False(desligada.Valor!.Configurada);
        Assert.False(desligada.Valor.TokenEntradaInformado);
        Assert.Equal("", Gravado(CaixaPrevisioConfiguracaoService.ChaveTokenEntrada));
        Assert.False(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
    }

    [Fact]
    public async Task Desligar_o_imap_mantendo_o_token_esquece_a_falha_e_recomeca_o_controle()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        DadosCaixaPrevisioDto comToken = Gmail();
        comToken.TokenEntrada = Token;
        await servico.SalvarAsync(comToken, CancellationToken.None);
        CaixaPrevisio gravada = _db.CaixasPrevisio.Single();
        gravada.UltimoUid = 50;
        gravada.UltimaFalhaConexaoEm = _relogio.Agora.UtcDateTime;
        gravada.UltimoErroConexao = "senha recusada";
        _db.SaveChanges();

        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(SoWorker(token: ""), CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.False(salvo.Valor!.LeImap);
        Assert.True(salvo.Valor.TokenEntradaInformado);
        CaixaPrevisio linha = Linha();
        Assert.Null(linha.UltimoUid);
        Assert.Null(linha.UltimoErroConexao);
        Assert.Equal("", Gravado(CaixaPrevisioConfiguracaoService.ChaveSenha));
    }

    [Fact]
    public async Task Token_do_servidor_vale_antes_de_salvar_e_e_copiado_protegido_ao_salvar()
    {
        CaixaPrevisioOptions servidor = Servidor();
        servidor.TokenEntrada = Token;
        CaixaPrevisioConfiguracaoService servico = Servico(servidor);

        CaixaPrevisioConfiguracaoDto antes = await servico.ObterAsync(CancellationToken.None);
        Assert.True(antes.TokenEntradaInformado);
        Assert.True(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
        Assert.Equal("", (await servico.VigenteAsync(CancellationToken.None)).TokenEntrada);

        var dados = new DadosCaixaPrevisioDto();
        dados.Endereco = "notas@previsio.softioconsultoria.com.br";
        Resultado<CaixaPrevisioConfiguracaoDto> salvo = await servico.SalvarAsync(dados, CancellationToken.None);

        Assert.True(salvo.Sucesso, salvo.Mensagem);
        Assert.Equal(CaixaPrevisioConfiguracaoService.OrigemTela, salvo.Valor!.Origem);
        Assert.True(salvo.Valor.TokenEntradaInformado);
        Assert.DoesNotContain(Token, Gravado(CaixaPrevisioConfiguracaoService.ChaveTokenEntrada));
        Assert.True(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdee")]
    [InlineData("0123456789abcdef")]
    public async Task Token_errado_ou_vazio_nao_entra(string? token)
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(SoWorker(), CancellationToken.None);

        Assert.False(await servico.TokenEntradaValidoAsync(token, CancellationToken.None));
    }

    [Fact]
    public async Task Sem_token_gravado_nenhum_token_entra()
    {
        CaixaPrevisioConfiguracaoService servico = Servico(Servidor());

        Assert.False(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
    }

    [Fact]
    public async Task Token_gravado_ilegivel_nao_entra()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(SoWorker(), CancellationToken.None);
        ConfiguracaoSaas gravada = _db.ConfiguracoesSaas.Single(c => c.Chave == CaixaPrevisioConfiguracaoService.ChaveTokenEntrada);
        gravada.Valor = new ProtetorSegredos(new EphemeralDataProtectionProvider()).Proteger(Token);
        _db.SaveChanges();

        Assert.False(await servico.TokenEntradaValidoAsync(Token, CancellationToken.None));
    }

    [Fact]
    public async Task O_token_nunca_volta_para_a_tela()
    {
        CaixaPrevisioConfiguracaoService servico = Servico();
        await servico.SalvarAsync(SoWorker(), CancellationToken.None);

        string json = JsonSerializer.Serialize(await servico.ObterAsync(CancellationToken.None));

        Assert.DoesNotContain(Token, json);
        Assert.DoesNotContain(Gravado(CaixaPrevisioConfiguracaoService.ChaveTokenEntrada), json);
    }

    public void Dispose()
    {
        _db.Dispose();
    }
}
