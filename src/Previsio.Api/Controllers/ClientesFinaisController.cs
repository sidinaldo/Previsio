using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Empresas;

namespace Previsio.Api.Controllers;

/// <summary>
/// Modo BPO: os clientes finais da rede, o vínculo de cada empresa (CNPJ) e o uso que serve de base
/// à cobrança. Só a rede marcada como BPO; usuário de cliente final não chega aqui (só consulta).
/// </summary>
[ApiController]
public class ClientesFinaisController : PrevisioControllerBase
{
    private readonly ClientesFinaisService _clientesFinais;
    private readonly AcessoEmpresaService _acesso;
    private readonly AlertasClienteFinalService _alertas;

    public ClientesFinaisController(ClientesFinaisService clientesFinais, AcessoEmpresaService acesso, AlertasClienteFinalService alertas)
    {
        _alertas = alertas;
        _clientesFinais = clientesFinais;
        _acesso = acesso;
    }

    [HttpGet("api/clientes/{clienteId:int}/clientes-finais")]
    public async Task<ActionResult<List<ClienteFinalDto>>> Listar(int clienteId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _clientesFinais.ListarAsync(clienteId, cancelamento));
    }

    [HttpPost("api/clientes/{clienteId:int}/clientes-finais")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<ClienteFinalDto>> Criar(int clienteId, NovoClienteFinalDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _clientesFinais.CriarAsync(clienteId, dados, cancelamento));
    }

    /// <summary>
    /// Nome, para quem vão os alertas (Bpo, ClienteFinal ou Ambos) e ativo. Desativar tira o acesso
    /// dos usuários do cliente final na hora; as empresas continuam com o BPO.
    /// </summary>
    [HttpPut("api/clientes/{clienteId:int}/clientes-finais/{clienteFinalId:int}")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<ClienteFinalDto>> Alterar(
        int clienteId, int clienteFinalId, AlteracaoClienteFinalDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _clientesFinais.AlterarAsync(clienteId, clienteFinalId, dados, cancelamento));
    }

    /// <summary>WhatsApp, horários e fluxo de caixa do cliente final; o que vem nulo segue o BPO.</summary>
    [HttpGet("api/clientes/{clienteId:int}/clientes-finais/{clienteFinalId:int}/alertas")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<AlertasClienteFinalDto>> ObterAlertas(int clienteId, int clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _alertas.ObterAsync(clienteId, clienteFinalId, cancelamento));
    }

    [HttpPut("api/clientes/{clienteId:int}/clientes-finais/{clienteFinalId:int}/alertas")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<AlertasClienteFinalDto>> AlterarAlertas(
        int clienteId, int clienteFinalId, AlteracaoAlertasClienteFinalDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _alertas.AlterarAsync(clienteId, clienteFinalId, dados, cancelamento));
    }

    /// <summary>Clientes finais e CNPJs ativos do BPO (base do plano; a cobrança vem depois).</summary>
    [HttpGet("api/clientes/{clienteId:int}/bpo/uso")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<UsoBpoDto>> Uso(int clienteId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }
        return Responder(await _clientesFinais.UsoAsync(clienteId, cancelamento));
    }

    /// <summary>Liga a empresa a um cliente final da mesma rede; clienteFinalId nulo devolve ao BPO.</summary>
    [HttpPut("api/empresas/{empresaId:int}/cliente-final")]
    [Authorize(Roles = Perfis.GestaoUsuarios)]
    public async Task<ActionResult<EmpresaDto>> Vincular(int empresaId, VinculoClienteFinalDto dados, CancellationToken cancelamento)
    {
        bool permitido = await _acesso.PodeAcessarAsync(User, empresaId, cancelamento);
        if (!permitido)
        {
            return NotFound(EmpresasService.MensagemNaoEncontrada);
        }
        return Responder(await _clientesFinais.VincularEmpresaAsync(empresaId, dados.ClienteFinalId, cancelamento));
    }
}
