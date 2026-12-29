using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Contratos;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Comum;
using Previsio.Api.Autenticacao;

namespace Previsio.Api.Controllers;

[ApiController]
[Route("api/clientes")]
public class ClientesController : PrevisioControllerBase
{
    private readonly ClientesService _clientes;
    private readonly EmpresasService _empresas;
    private readonly ContratosService _contratos;
    private readonly ClientesFinaisService _clientesFinais;
    private readonly EscopoClienteFinalService _escopo;

    public ClientesController(
        ClientesService clientes, EmpresasService empresas, ContratosService contratos,
        ClientesFinaisService clientesFinais, EscopoClienteFinalService escopo)
    {
        _clientesFinais = clientesFinais;
        _escopo = escopo;
        _clientes = clientes;
        _empresas = empresas;
        _contratos = contratos;
    }

    /// <summary>
    /// A rede contratou: sai do teste grátis e volta a ser processada sem prazo.
    /// </summary>
    [HttpPost("{clienteId:int}/contratar")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ClienteDto>> Contratar(int clienteId, CancellationToken cancelamento)
    {
        return Responder(await _contratos.ContratarAsync(clienteId, cancelamento));
    }

    /// <summary>
    /// Mais dias de teste grátis (do fim atual, ou de hoje se já acabou).
    /// </summary>
    [HttpPost("{clienteId:int}/prorrogar-teste")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ClienteDto>> ProrrogarTeste(
        int clienteId, ProrrogacaoTesteDto dados, CancellationToken cancelamento)
    {
        return Responder(await _contratos.ProrrogarAsync(clienteId, dados.Dias, cancelamento));
    }

    [HttpGet]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<List<ClienteDto>> Listar(CancellationToken cancelamento)
    {
        List<ClienteDto> clientes = await _clientes.ListarAsync(cancelamento);
        // Rede BPO: clientes finais e CNPJs ativos, a base da cobrança
        List<int> bpos = clientes.Where(c => c.EhBpo).Select(c => c.Id).ToList();
        if (bpos.Count > 0)
        {
            Dictionary<int, UsoBpoDto> usos = await _clientesFinais.UsoDasRedesAsync(bpos, cancelamento);
            foreach (ClienteDto cliente in clientes)
            {
                if (usos.ContainsKey(cliente.Id))
                {
                    cliente.UsoBpo = usos[cliente.Id];
                }
            }
        }
        return clientes;
    }

    /// <summary>
    /// Admin vê qualquer cliente; o usuário de cliente, só o próprio.
    /// </summary>
    [HttpGet("{clienteId:int}")]
    [PermiteClienteFinal]
    public async Task<ActionResult<ClienteDto>> Obter(int clienteId, CancellationToken cancelamento)
    {
        // Cliente de outro usuário responde igual a inexistente, para não revelar ids
        if (!User.PodeAcessarCliente(clienteId))
        {
            return NotFound(ClientesService.MensagemNaoEncontrado);
        }

        Resultado<ClienteDto> resultado = await _clientes.ObterAsync(clienteId, cancelamento);
        if (resultado.Sucesso && User.EhDeClienteFinal())
        {
            // Usuário de cliente final só consulta: sem a configuração do BPO (caixa de e-mail e aplicativo do ERP)
            ClienteDto dto = resultado.Valor!;
            dto.ImapHost = "";
            dto.ImapUsuario = "";
            dto.ErpClientId = null;
            dto.ErpClientSecretCadastrado = false;
            // O plano e o limite são entre o BPO e a Soft.IO
            dto.PlanoId = null;
            dto.PlanoNome = null;
            dto.AvisoLimite = null;
        }
        return Responder(resultado);
    }

    /// <summary>
    /// Altera os campos preenchidos. A senha do IMAP só troca se vier preenchida.
    /// Desativar o cliente derruba na hora as sessões dos usuários dele.
    /// </summary>
    [HttpPut("{clienteId:int}")]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ClienteDto>> Alterar(
        int clienteId, AlteracaoClienteDto dados, CancellationToken cancelamento)
    {
        return Responder(await _clientes.AlterarAsync(clienteId, dados, cancelamento));
    }

    [HttpPost]
    [Authorize(Roles = Perfis.Admin)]
    public async Task<ActionResult<ClienteDto>> Criar(NovoClienteDto dados, CancellationToken cancelamento)
    {
        return Responder(await _clientes.CriarAsync(dados, cancelamento));
    }

    /// <summary>
    /// Empresas da rede. Rede BPO: "clienteFinalId" filtra as de um cliente final (0 = as sem cliente
    /// final); o usuário de cliente final recebe só as dele, sem os dados de configuração.
    /// </summary>
    [HttpGet("{clienteId:int}/empresas")]
    [PermiteClienteFinal]
    public async Task<ActionResult<List<EmpresaDto>>> ListarEmpresas(
        int clienteId, [FromQuery] int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return Forbid();
        }
        Resultado<int?> escopo = await _escopo.ResolverAsync(User, clienteId, clienteFinalId, cancelamento);
        if (!escopo.Sucesso)
        {
            return Erro(escopo);
        }

        return await _empresas.ListarDoClienteAsync(clienteId, escopo.Valor, User.EhDeClienteFinal(), cancelamento);
    }

    [HttpPost("{clienteId:int}/empresas")]
    [SoQuemVeTodos]
    public async Task<ActionResult<EmpresaDto>> CriarEmpresa(
        int clienteId, NovaEmpresaDto dados, CancellationToken cancelamento)
    {
        if (!User.PodeAcessarCliente(clienteId))
        {
            return Forbid();
        }

        return Responder(await _empresas.CriarAsync(clienteId, dados, cancelamento));
    }
}
