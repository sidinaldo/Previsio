using Microsoft.AspNetCore.Mvc;
using Previsio.Api.Autenticacao;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.WhatsApp;

namespace Previsio.Api.Controllers;

/// <summary>
/// O WhatsApp do usuário logado: número e consentimento para receber os alertas. Sempre o próprio
/// usuário (o id vem do token), nunca o de outra pessoa.
/// O usuário de cliente final do BPO também usa: é ele quem autoriza o próprio número.
/// </summary>
[ApiController]
[PermiteClienteFinal]
[Route("api/auth/whatsapp")]
public class MeuWhatsAppController : PrevisioControllerBase
{
    private readonly MeuWhatsAppService _meuWhatsApp;

    public MeuWhatsAppController(MeuWhatsAppService meuWhatsApp)
    {
        _meuWhatsApp = meuWhatsApp;
    }

    [HttpGet]
    public async Task<ActionResult<MeuWhatsAppDto>> Obter(CancellationToken cancelamento)
    {
        int? usuarioId = User.UsuarioId();
        if (!usuarioId.HasValue)
        {
            return Unauthorized();
        }
        return Responder(await _meuWhatsApp.ObterAsync(usuarioId.Value, cancelamento));
    }

    [HttpPut]
    public async Task<ActionResult<MeuWhatsAppDto>> Alterar(MeuWhatsAppDto dados, CancellationToken cancelamento)
    {
        int? usuarioId = User.UsuarioId();
        if (!usuarioId.HasValue)
        {
            return Unauthorized();
        }
        return Responder(await _meuWhatsApp.AlterarAsync(usuarioId.Value, dados, cancelamento));
    }
}
