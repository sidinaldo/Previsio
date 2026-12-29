using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Categorias;

/// <summary>
/// Escolhe a categoria do Bling para as contas de uma nota, nesta ordem:
/// 1) regra do fornecedor (pelo nome da categoria): a do cliente final do BPO e depois a geral da rede;
/// 2) a categoria da última conta desse fornecedor no Bling da empresa (aprende com quem corrigiu lá);
/// 3) a categoria padrão do cliente final, a da rede ou, sem ela, a automática (Categorias:PadraoAutomatico).
/// As regras e a padrão são nomes: vale a categoria de mesmo nome no Bling da empresa. Se a empresa
/// não tiver a da regra, vale o próximo passo; se não tiver a padrão da rede, a conta vai sem categoria.
/// </summary>
public class CategoriaLancamentoService
{
    private readonly IRepositorio<RegraCategoria> _regras;
    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<ContaPagarSincronizada> _contas;
    private readonly IRepositorio<CategoriaFinanceira> _categorias;
    private readonly CategoriasBlingService _categoriasBling;
    private readonly CategoriasOptions _opcoes;

    public CategoriaLancamentoService(
        IRepositorio<RegraCategoria> regras,
        IRepositorio<Cliente> clientes,
        IRepositorio<ContaPagarSincronizada> contas,
        IRepositorio<CategoriaFinanceira> categorias,
        CategoriasBlingService categoriasBling,
        IOptions<CategoriasOptions> opcoes)
    {
        _opcoes = opcoes.Value;
        _regras = regras;
        _clientes = clientes;
        _contas = contas;
        _categorias = categorias;
        _categoriasBling = categoriasBling;
    }

    /// <summary>Id da categoria no Bling da empresa, ou null para lançar sem categoria.</summary>
    public async Task<long?> EscolherAsync(
        NotaFiscal nota, Empresa empresa, long contatoId, string conta, string token, CancellationToken cancelamento)
    {
        // Garante a lista de categorias da empresa (busca no Bling se ainda não tem)
        await _categoriasBling.AtualizarSePrecisoAsync(empresa, conta, token, DateTime.UtcNow, cancelamento);
        await _categorias.SalvarAsync(cancelamento);

        // 1) Regra do fornecedor: a do cliente final (BPO) e depois a geral da rede. Se a empresa não tem
        // a categoria da regra, segue para o próximo passo
        string cnpj = RegrasCategoria.ApenasDigitos(nota.CnpjFornecedor);
        int clienteId = nota.ClienteId;
        ClienteFinal? clienteFinal = await ClienteFinalDaEmpresaAsync(empresa, cancelamento);
        int? clienteFinalId = clienteFinal?.Id;
        List<string> regras = await _regras.ConsultarSomenteLeitura()
            .Where(r => r.ClienteId == clienteId && r.CnpjFornecedor == cnpj
                && (r.ClienteFinalId == null || r.ClienteFinalId == clienteFinalId))
            .OrderBy(r => r.ClienteFinalId == null ? 1 : 0)
            .Select(r => r.Categoria)
            .ToListAsync(cancelamento);
        foreach (string regra in regras)
        {
            long? daRegra = await PorNomeAsync(empresa.Id, regra, cancelamento);
            if (daRegra.HasValue)
            {
                return daRegra;
            }
        }

        // 2) Última conta desse fornecedor no Bling da empresa com categoria
        int empresaId = empresa.Id;
        long? aprendida = await _contas.ConsultarSomenteLeitura()
            .Where(c => c.EmpresaId == empresaId && c.ErpContatoId == contatoId && c.CategoriaErpId != null)
            .OrderByDescending(c => c.CategoriaConferidaEm)
            .ThenByDescending(c => c.Vencimento)
            .Select(c => c.CategoriaErpId)
            .FirstOrDefaultAsync(cancelamento);
        if (aprendida.HasValue)
        {
            return aprendida;
        }

        // 3) Categoria padrão do cliente final (BPO); sem ela, ou se a empresa não a tem, a da rede ou a automática
        if (clienteFinal != null && !string.IsNullOrWhiteSpace(clienteFinal.CategoriaPadrao))
        {
            long? doClienteFinal = await PorNomeAsync(empresa.Id, clienteFinal.CategoriaPadrao, cancelamento);
            if (doClienteFinal.HasValue)
            {
                return doClienteFinal;
            }
        }
        string? padrao = await _clientes.ConsultarSomenteLeitura()
            .Where(c => c.Id == clienteId)
            .Select(c => c.CategoriaPadrao)
            .FirstOrDefaultAsync(cancelamento);
        if (string.IsNullOrWhiteSpace(padrao))
        {
            padrao = _opcoes.PadraoAutomaticoValido();
        }
        if (padrao == null)
        {
            return null;
        }
        return await PorNomeAsync(empresa.Id, padrao, cancelamento);
    }

    /// <summary>O cliente final dono da empresa; nulo fora do modo BPO ou sem vínculo.</summary>
    private async Task<ClienteFinal?> ClienteFinalDaEmpresaAsync(Empresa empresa, CancellationToken cancelamento)
    {
        if (!empresa.ClienteFinalId.HasValue)
        {
            return null;
        }
        int id = empresa.ClienteFinalId.Value;
        return await Bpo.EscopoRegras.DaRede(_clientes.ConsultarSomenteLeitura(), empresa.ClienteId)
            .FirstOrDefaultAsync(f => f.Id == id, cancelamento);
    }

    private async Task<long?> PorNomeAsync(int empresaId, string nome, CancellationToken cancelamento)
    {
        string procurado = RegrasCategoria.Normalizar(nome);
        List<CategoriaFinanceira> categorias = await _categorias.ConsultarSomenteLeitura()
            .Where(c => c.EmpresaId == empresaId && c.Tipo != RegrasCategoria.TipoReceita)
            .ToListAsync(cancelamento);
        foreach (CategoriaFinanceira categoria in categorias)
        {
            if (RegrasCategoria.Normalizar(categoria.Descricao) == procurado)
            {
                return categoria.ErpId;
            }
        }
        return null;
    }
}
