using Previsio.Core.Abstracoes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Previsio.Api.Autenticacao;
using Previsio.Core.Entidades;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Mapeamentos;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Api.Controllers;

/// <summary>
/// Login e dados do próprio usuário.
/// </summary>
[ApiController]
[Route("api/auth")]
[PermiteClienteFinal]
public class AutenticacaoController : PrevisioControllerBase
{
    // Mesma resposta exista ou não o e-mail: não revela quem tem acesso
    public const string MensagemPedidoRedefinicao =
        "Se o e-mail estiver cadastrado, enviamos um link para criar uma nova senha. Ele vale por 1 hora.";

    private readonly AutenticacaoService _autenticacao;
    private readonly RedefinicaoSenhaService _redefinicao;
    private readonly GeradorTokenJwt _gerador;
    private readonly IEscopoDados? _escopo;

    // "escopo": filtro de rede; as rotas sem login (login, esqueci e redefinir a senha) ainda não sabem
    // a rede e leem o usuário em modo sistema
    public AutenticacaoController(
        AutenticacaoService autenticacao, RedefinicaoSenhaService redefinicao, GeradorTokenJwt gerador, IEscopoDados? escopo = null)
    {
        _autenticacao = autenticacao;
        _redefinicao = redefinicao;
        _gerador = gerador;
        _escopo = escopo;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesRequisicao.Login)]
    public async Task<ActionResult<RespostaLoginDto>> Login(LoginDto dados, CancellationToken cancelamento)
    {
        using IDisposable sistema = EscopoDadosOpcional.Sistema(_escopo);
        Usuario? usuario = await _autenticacao.AutenticarAsync(dados.Email, dados.Senha, cancelamento);
        if (usuario == null)
        {
            return Unauthorized("E-mail ou senha inválidos.");
        }

        return await MontarRespostaAsync(usuario, cancelamento);
    }

    [HttpGet("eu")]
    public async Task<ActionResult<UsuarioDto>> Eu(CancellationToken cancelamento)
    {
        Usuario? usuario = await BuscarUsuarioLogadoAsync(cancelamento);
        if (usuario == null)
        {
            return Unauthorized();
        }

        UsuarioDto dto = UsuarioMapeamento.ParaDto(usuario);
        dto.ErpNome = await _autenticacao.NomeErpDaRedeAsync(usuario, cancelamento);
        await _autenticacao.PreencherBpoAsync(usuario, dto, cancelamento);
        return dto;
    }

    /// <summary>
    /// Troca a senha do próprio usuário. Os outros tokens dele deixam de valer
    /// e a resposta traz um token novo para continuar usando.
    /// </summary>
    [HttpPost("trocar-senha")]
    [EnableRateLimiting(LimitesRequisicao.Login)]
    public async Task<ActionResult<RespostaLoginDto>> TrocarSenha(TrocaSenhaDto dados, CancellationToken cancelamento)
    {
        Usuario? usuario = await BuscarUsuarioLogadoAsync(cancelamento);
        if (usuario == null)
        {
            return Unauthorized();
        }

        Resultado resultado = await _autenticacao.TrocarSenhaAsync(usuario, dados.SenhaAtual, dados.NovaSenha, cancelamento);
        if (!resultado.Sucesso)
        {
            return BadRequest(resultado.Mensagem);
        }

        return await MontarRespostaAsync(usuario, cancelamento);
    }

    /// <summary>
    /// "Esqueci minha senha": envia o link por e-mail. Responde sempre igual.
    /// </summary>
    [HttpPost("esqueci-senha")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesRequisicao.Login)]
    public async Task<ActionResult<string>> EsqueciSenha(EsqueciSenhaDto dados, CancellationToken cancelamento)
    {
        using IDisposable sistema = EscopoDadosOpcional.Sistema(_escopo);
        await _redefinicao.SolicitarAsync(dados.Email, cancelamento);
        return MensagemPedidoRedefinicao;
    }

    /// <summary>
    /// Nova senha pelo link do e-mail. As sessões abertas do usuário caem; ele entra de novo pelo login.
    /// </summary>
    [HttpPost("redefinir-senha")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesRequisicao.Login)]
    public async Task<IActionResult> RedefinirSenha(RedefinirSenhaDto dados, CancellationToken cancelamento)
    {
        using IDisposable sistema = EscopoDadosOpcional.Sistema(_escopo);
        return Responder(await _redefinicao.RedefinirAsync(dados.Token, dados.NovaSenha, cancelamento), () => NoContent());
    }

    private async Task<Usuario?> BuscarUsuarioLogadoAsync(CancellationToken cancelamento)
    {
        int? usuarioId = User.UsuarioId();
        if (!usuarioId.HasValue)
        {
            return null;
        }

        return await _autenticacao.ObterUsuarioAsync(usuarioId.Value, cancelamento);
    }

    private async Task<RespostaLoginDto> MontarRespostaAsync(Usuario usuario, CancellationToken cancelamento)
    {
        TokenGerado token = _gerador.Gerar(usuario);

        var resposta = new RespostaLoginDto();
        resposta.Token = token.Token;
        resposta.ExpiraEm = token.ExpiraEm;
        resposta.Usuario = UsuarioMapeamento.ParaDto(usuario);
        resposta.Usuario.ErpNome = await _autenticacao.NomeErpDaRedeAsync(usuario, cancelamento);
        await _autenticacao.PreencherBpoAsync(usuario, resposta.Usuario, cancelamento);
        return resposta;
    }
}
