using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Fila;

namespace Previsio.Api.Controllers;

/// <summary>
/// Fila do dia da equipe do BPO. O usuário de cliente final não chega aqui, e quem só vê a carteira
/// recebe só os clientes finais dela.
/// </summary>
[ApiController]
public class FilaController : PrevisioControllerBase
{
    private readonly FilaService _fila;
    private readonly ConfiguracaoFilaService _configuracao;
    private readonly EscopoClienteFinalService _escopo;

    public FilaController(FilaService fila, ConfiguracaoFilaService configuracao, EscopoClienteFinalService escopo)
    {
        _fila = fila;
        _configuracao = configuracao;
        _escopo = escopo;
    }

    [HttpGet("api/clientes/{clienteId:int}/fila")]
    public async Task<ActionResult<FilaDto>> Obter(int clienteId, [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        if (!escopo.Sucesso)
        {
            return Erro(escopo);
        }
        return Responder(await _fila.ObterAsync(clienteId, escopo.Valor, cancelamento));
    }

    /// <summary>Tira os itens da fila até a data, com o motivo; vale para a equipe toda.</summary>
    [HttpPost("api/clientes/{clienteId:int}/fila/adiar")]
    public async Task<ActionResult<bool>> Adiar(int clienteId, AdiarFilaDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _fila.AdiarAsync(clienteId, User.UsuarioId(), dados, cancelamento));
    }

    [HttpPost("api/clientes/{clienteId:int}/fila/retomar")]
    public async Task<ActionResult<bool>> Retomar(int clienteId, RetomarFilaDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _fila.RetomarAsync(clienteId, dados, cancelamento));
    }

    [HttpGet("api/clientes/{clienteId:int}/fila/configuracao")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<ConfiguracaoFilaDto>> ObterConfiguracao(int clienteId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _configuracao.ObterAsync(clienteId, cancelamento));
    }

    [HttpPut("api/clientes/{clienteId:int}/fila/configuracao")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<ConfiguracaoFilaDto>> AlterarConfiguracao(int clienteId, ConfiguracaoFilaDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _configuracao.AlterarAsync(clienteId, dados, cancelamento));
    }
}
