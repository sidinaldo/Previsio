using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Aplicacao.Categorias;

/// <summary>
/// Configuração das categorias da rede: categoria padrão e regras "fornecedor → categoria".
/// As categorias são escolhidas pelo nome; o card avisa em quais empresas o nome não existe no Bling.
/// </summary>
public class CategoriasService
{
    public const string MensagemRegraNaoEncontrada = "Regra não encontrada.";

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<CategoriaFinanceira> _categorias;
    private readonly IRepositorio<RegraCategoria> _regras;
    private readonly IRepositorio<NotaFiscal> _notas;
    private readonly CategoriasOptions _opcoes;

    public CategoriasService(
        IRepositorio<Cliente> clientes,
        IRepositorio<Empresa> empresas,
        IRepositorio<CategoriaFinanceira> categorias,
        IRepositorio<RegraCategoria> regras,
        IRepositorio<NotaFiscal> notas,
        IOptions<CategoriasOptions> opcoes)
    {
        _opcoes = opcoes.Value;
        _clientes = clientes;
        _empresas = empresas;
        _categorias = categorias;
        _regras = regras;
        _notas = notas;
    }

    public Task<Resultado<ConfiguracaoCategoriasDto>> ObterAsync(int clienteId, CancellationToken cancelamento)
    {
        return ObterAsync(clienteId, null, cancelamento);
    }

    /// <summary>Nulo = as gerais da rede; com clienteFinalId, só as deste cliente final do BPO.</summary>
    public async Task<Resultado<ConfiguracaoCategoriasDto>> ObterAsync(
        int clienteId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Cliente? cliente = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        ClienteFinal? clienteFinal = null;
        if (clienteFinalId.HasValue)
        {
            int id = clienteFinalId.Value;
            clienteFinal = await Bpo.EscopoRegras.DaRede(_clientes.ConsultarSomenteLeitura(), clienteId)
                .FirstOrDefaultAsync(f => f.Id == id, cancelamento);
            if (clienteFinal == null)
            {
                return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(Bpo.EscopoClienteFinalService.MensagemNaoEncontrado);
            }
        }

        CategoriasDaRede rede = await CarregarRedeAsync(clienteId, clienteFinalId, cancelamento);
        var dto = new ConfiguracaoCategoriasDto();
        dto.CategoriaPadrao = cliente.CategoriaPadrao;
        dto.PadraoAutomatico = _opcoes.PadraoAutomaticoValido();
        dto.Opcoes = rede.Opcoes();
        dto.EmpresasSemCategorias = rede.EmpresasSemCategorias();
        // A que vale de fato: a escolhida pela rede ou, sem ela, a automática
        string? padraoEmUso = cliente.CategoriaPadrao;
        if (string.IsNullOrWhiteSpace(padraoEmUso))
        {
            padraoEmUso = dto.PadraoAutomatico;
        }
        if (clienteFinal != null)
        {
            // Sem padrão próprio, o cliente final herda o geral
            dto.CategoriaPadrao = clienteFinal.CategoriaPadrao;
            dto.PadraoGeral = padraoEmUso;
            if (!string.IsNullOrWhiteSpace(clienteFinal.CategoriaPadrao))
            {
                padraoEmUso = clienteFinal.CategoriaPadrao;
            }
        }
        if (padraoEmUso != null)
        {
            dto.PadraoAusenteEm = rede.AusenteEm(padraoEmUso);
        }

        List<RegraCategoria> regras = await _regras.ConsultarSomenteLeitura()
            .Where(r => r.ClienteId == clienteId && r.ClienteFinalId == clienteFinalId)
            .ToListAsync(cancelamento);
        List<FornecedorDaRedeDto> fornecedores = await FornecedoresDaRede.ListarAsync(
            Bpo.FiltroClienteFinal.Notas(_notas.ConsultarSomenteLeitura(), clienteFinalId), clienteId, cancelamento);
        var nomesFornecedores = new Dictionary<string, string>();
        foreach (FornecedorDaRedeDto fornecedor in fornecedores)
        {
            nomesFornecedores[fornecedor.Cnpj] = fornecedor.Nome;
        }

        foreach (RegraCategoria regra in regras)
        {
            var item = new RegraCategoriaDto();
            item.Id = regra.Id;
            item.CnpjFornecedor = regra.CnpjFornecedor;
            string? nome;
            if (nomesFornecedores.TryGetValue(regra.CnpjFornecedor, out nome))
            {
                item.FornecedorNome = nome;
            }
            item.Categoria = regra.Categoria;
            item.AusenteEm = rede.AusenteEm(regra.Categoria);
            dto.Regras.Add(item);
        }
        dto.Regras = dto.Regras.OrderBy(r => r.FornecedorNome ?? r.CnpjFornecedor).ToList();
        dto.Fornecedores = fornecedores;
        return Resultado<ConfiguracaoCategoriasDto>.Ok(dto);
    }

    public async Task<Resultado<ConfiguracaoCategoriasDto>> AlterarPadraoAsync(
        int clienteId, int? clienteFinalId, CategoriaPadraoDto dados, CancellationToken cancelamento)
    {
        Cliente? cliente = await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        ClienteFinal? clienteFinal = null;
        if (clienteFinalId.HasValue)
        {
            int id = clienteFinalId.Value;
            clienteFinal = await Bpo.EscopoRegras.DaRede(_clientes.Consultar(), clienteId)
                .FirstOrDefaultAsync(f => f.Id == id, cancelamento);
            if (clienteFinal == null)
            {
                return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(Bpo.EscopoClienteFinalService.MensagemNaoEncontrado);
            }
        }

        string categoria = (dados.Categoria ?? "").Trim();
        string? escolhido = null;
        if (categoria != "")
        {
            CategoriasDaRede rede = await CarregarRedeAsync(clienteId, clienteFinalId, cancelamento);
            string? nome = rede.NomeExistente(categoria);
            if (nome == null)
            {
                return Resultado<ConfiguracaoCategoriasDto>.Invalido(MensagemCategoriaInexistente(clienteFinalId, categoria));
            }
            escolhido = nome;
        }
        if (clienteFinal != null)
        {
            clienteFinal.CategoriaPadrao = escolhido;
        }
        else
        {
            cliente.CategoriaPadrao = escolhido;
        }
        await _clientes.SalvarAsync(cancelamento);
        return await ObterAsync(clienteId, clienteFinalId, cancelamento);
    }

    public async Task<Resultado<ConfiguracaoCategoriasDto>> SalvarRegraAsync(
        int clienteId, int? clienteFinalId, NovaRegraCategoriaDto dados, CancellationToken cancelamento)
    {
        bool existe = await _clientes.ExisteAsync(c => c.Id == clienteId, cancelamento);
        if (!existe)
        {
            return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        if (!await Bpo.EscopoRegras.ExisteAsync(_clientes.ConsultarSomenteLeitura(), clienteId, clienteFinalId, cancelamento))
        {
            return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(Bpo.EscopoClienteFinalService.MensagemNaoEncontrado);
        }

        string cnpj = RegrasCategoria.ApenasDigitos(dados.CnpjFornecedor);
        if (cnpj.Length != 11 && cnpj.Length != 14)
        {
            return Resultado<ConfiguracaoCategoriasDto>.Invalido("Informe o CNPJ (ou CPF) do fornecedor.");
        }
        string categoria = (dados.Categoria ?? "").Trim();
        if (categoria == "")
        {
            return Resultado<ConfiguracaoCategoriasDto>.Invalido("Escolha a categoria.");
        }
        CategoriasDaRede rede = await CarregarRedeAsync(clienteId, clienteFinalId, cancelamento);
        string? nome = rede.NomeExistente(categoria);
        if (nome == null)
        {
            return Resultado<ConfiguracaoCategoriasDto>.Invalido(MensagemCategoriaInexistente(clienteFinalId, categoria));
        }

        // Uma regra por fornecedor: se já existe, troca a categoria
        RegraCategoria? regra = await _regras.Consultar()
            .FirstOrDefaultAsync(r => r.ClienteId == clienteId && r.ClienteFinalId == clienteFinalId && r.CnpjFornecedor == cnpj, cancelamento);
        if (regra == null)
        {
            regra = new RegraCategoria();
            regra.ClienteId = clienteId;
            regra.ClienteFinalId = clienteFinalId;
            regra.CnpjFornecedor = cnpj;
            _regras.Adicionar(regra);
        }
        regra.Categoria = nome;
        await _regras.SalvarAsync(cancelamento);
        return await ObterAsync(clienteId, clienteFinalId, cancelamento);
    }

    public async Task<Resultado<ConfiguracaoCategoriasDto>> RemoverRegraAsync(
        int clienteId, int regraId, bool soDeClienteFinal, CancellationToken cancelamento)
    {
        RegraCategoria? regra = await _regras.Consultar()
            .FirstOrDefaultAsync(r => r.Id == regraId && r.ClienteId == clienteId
                && (!soDeClienteFinal || r.ClienteFinalId != null), cancelamento);
        if (regra == null)
        {
            return Resultado<ConfiguracaoCategoriasDto>.NaoEncontrado(MensagemRegraNaoEncontrada);
        }
        int? clienteFinalId = regra.ClienteFinalId;
        _regras.Remover(regra);
        await _regras.SalvarAsync(cancelamento);
        return await ObterAsync(clienteId, clienteFinalId, cancelamento);
    }

    private static string MensagemCategoriaInexistente(int? clienteFinalId, string categoria)
    {
        return "A categoria \"" + categoria + "\" não existe no Bling de nenhuma empresa " + (clienteFinalId.HasValue ? "deste cliente final." : "da rede.");
    }

    private async Task<CategoriasDaRede> CarregarRedeAsync(int clienteId, int? clienteFinalId, CancellationToken cancelamento)
    {
        List<Empresa> empresas = await Bpo.FiltroClienteFinal.Empresas(_empresas.ConsultarSomenteLeitura(), clienteFinalId)
            .Where(e => e.ClienteId == clienteId && e.Ativo && e.ErpRefreshTokenProtegido != null)
            .OrderBy(e => e.Nome)
            .ToListAsync(cancelamento);
        List<int> ids = empresas.Select(e => e.Id).ToList();
        List<CategoriaFinanceira> categorias = await _categorias.ConsultarSomenteLeitura()
            .Where(k => ids.Contains(k.EmpresaId) && k.Tipo != RegrasCategoria.TipoReceita)
            .OrderBy(k => k.EmpresaId)
            .ThenBy(k => k.ErpId)
            .ToListAsync(cancelamento);
        return new CategoriasDaRede(empresas, categorias);
    }
}
