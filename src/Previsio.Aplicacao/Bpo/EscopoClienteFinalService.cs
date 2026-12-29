using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Comum;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Bpo;

/// <summary>
/// Decide de qual cliente final são os dados de uma consulta da rede (painel, dossiê, contas, notas).
/// Quem chama já conferiu que o usuário pode acessar a rede (ClienteId); isto só estreita.
/// - Usuário de cliente final: sempre o dele; pedir outro responde 403.
/// - Usuário do BPO e admin: o pedido (ou nenhum filtro), desde que o cliente final seja desta rede.
/// - Equipe do BPO restrita à carteira: o filtro global do banco só mostra os clientes finais dela.
/// - Rede que não é BPO: o filtro não existe (404 se pedido).
/// </summary>
public class EscopoClienteFinalService
{
    public const string MensagemNaoEncontrado = "Cliente final não encontrado.";

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<ClienteFinal> _clientesFinais;
    private readonly IRepositorio<Empresa> _empresas;

    public EscopoClienteFinalService(
        IRepositorio<Cliente> clientes, IRepositorio<ClienteFinal> clientesFinais, IRepositorio<Empresa> empresas)
    {
        _clientes = clientes;
        _clientesFinais = clientesFinais;
        _empresas = empresas;
    }

    /// <summary>
    /// O filtro de cliente final a aplicar: nulo = sem filtro; 0 = só as empresas sem cliente final.
    /// </summary>
    public async Task<Resultado<int?>> ResolverAsync(
        ClaimsPrincipal usuario, int clienteId, int? pedido, CancellationToken cancelamento)
    {
        int? proprio = usuario.ClienteFinalId();
        if (proprio.HasValue)
        {
            if (pedido.HasValue && pedido.Value != proprio.Value)
            {
                return Resultado<int?>.Proibido();
            }
            return Resultado<int?>.Ok(proprio.Value);
        }

        if (!pedido.HasValue)
        {
            return Resultado<int?>.Ok(null);
        }

        bool bpo = await _clientes.ExisteAsync(c => c.Id == clienteId && c.EhBpo, cancelamento);
        if (!bpo)
        {
            return Resultado<int?>.NaoEncontrado(MensagemNaoEncontrado);
        }
        if (pedido.Value == FiltroClienteFinal.SemClienteFinal)
        {
            if (usuario.SoCarteira())
            {
                return Resultado<int?>.Proibido();
            }
            return Resultado<int?>.Ok(FiltroClienteFinal.SemClienteFinal);
        }
        int id = pedido.Value;
        bool existe = await _clientesFinais.ExisteAsync(f => f.Id == id && f.ClienteId == clienteId, cancelamento);
        if (!existe)
        {
            return Resultado<int?>.NaoEncontrado(MensagemNaoEncontrado);
        }
        return Resultado<int?>.Ok(id);
    }

    /// <summary>
    /// Para rotas por empresa: o usuário de cliente final só consulta as empresas do cliente final dele
    /// (as outras respondem 403). Os demais seguem a regra de sempre (AcessoEmpresaService).
    /// </summary>
    public async Task<bool> EmpresaNoEscopoAsync(ClaimsPrincipal usuario, int empresaId, CancellationToken cancelamento)
    {
        int? proprio = usuario.ClienteFinalId();
        if (!proprio.HasValue)
        {
            return true;
        }
        int id = proprio.Value;
        return await _empresas.ExisteAsync(e => e.Id == empresaId && e.ClienteFinalId == id, cancelamento);
    }

    public Task<bool> EhBpoAsync(int clienteId, CancellationToken cancelamento)
    {
        return _clientes.ExisteAsync(c => c.Id == clienteId && c.EhBpo, cancelamento);
    }

    /// <summary>Nome do cliente final do filtro (para títulos de relatório e e-mail); nulo sem filtro.</summary>
    public async Task<string?> NomeAsync(int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!clienteFinalId.HasValue)
        {
            return null;
        }
        if (clienteFinalId.Value == FiltroClienteFinal.SemClienteFinal)
        {
            return ClientesFinaisService.NomeSemClienteFinal;
        }
        int id = clienteFinalId.Value;
        return await _clientesFinais.ConsultarSomenteLeitura()
            .Where(f => f.Id == id)
            .Select(f => f.Nome)
            .FirstOrDefaultAsync(cancelamento);
    }
}
