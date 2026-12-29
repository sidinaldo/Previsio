using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Empresas;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Bpo;

/// <summary>
/// Clientes finais de um BPO: cadastro, vínculo das empresas (CNPJs) e a contagem que serve de base
/// à cobrança. Tudo só existe na rede marcada como BPO; nas outras redes responde que não é BPO.
/// </summary>
public class ClientesFinaisService
{
    public const int TamanhoMaximoNome = 200;
    public const string NomeSemClienteFinal = "Sem cliente final";
    public const string MensagemNaoBpo = "Esta rede não está no modo BPO.";
    public const string MensagemNomeEmUso = "Já existe um cliente final com esse nome.";
    public const string MensagemDestino = "Para quem vão os alertas: Bpo, ClienteFinal ou Ambos.";
    public const string MensagemInativo = "Este cliente final está desativado.";

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<ClienteFinal> _clientesFinais;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<Usuario> _usuarios;

    public ClientesFinaisService(
        IRepositorio<Cliente> clientes,
        IRepositorio<ClienteFinal> clientesFinais,
        IRepositorio<Empresa> empresas,
        IRepositorio<Usuario> usuarios)
    {
        _clientes = clientes;
        _clientesFinais = clientesFinais;
        _empresas = empresas;
        _usuarios = usuarios;
    }

    public async Task<Resultado<List<ClienteFinalDto>>> ListarAsync(int clienteId, CancellationToken cancelamento)
    {
        Resultado erro = await ConferirBpoAsync(clienteId, cancelamento);
        if (!erro.Sucesso)
        {
            return Repassar<List<ClienteFinalDto>>(erro);
        }

        List<ClienteFinal> lista = await _clientesFinais.ConsultarSomenteLeitura()
            .Where(f => f.ClienteId == clienteId)
            .OrderBy(f => f.Nome)
            .ToListAsync(cancelamento);
        var empresas = await _empresas.ConsultarSomenteLeitura()
            .Where(e => e.ClienteId == clienteId && e.Ativo && e.ClienteFinalId != null)
            .GroupBy(e => e.ClienteFinalId)
            .Select(g => new { Id = g.Key, Quantidade = g.Count() })
            .ToListAsync(cancelamento);
        var usuarios = await _usuarios.ConsultarSomenteLeitura()
            .Where(u => u.ClienteId == clienteId && u.Ativo && u.ClienteFinalId != null)
            .GroupBy(u => u.ClienteFinalId)
            .Select(g => new { Id = g.Key, Quantidade = g.Count() })
            .ToListAsync(cancelamento);

        List<Usuario> operadores = await _usuarios.ConsultarSomenteLeitura()
            .Include(u => u.Carteira)
            .Where(u => u.ClienteId == clienteId && u.Ativo && u.SoCarteira)
            .OrderBy(u => u.Nome)
            .ToListAsync(cancelamento);

        var resposta = new List<ClienteFinalDto>();
        foreach (ClienteFinal clienteFinal in lista)
        {
            ClienteFinalDto dto = ParaDto(clienteFinal);
            var deEmpresas = empresas.FirstOrDefault(e => e.Id == clienteFinal.Id);
            if (deEmpresas != null)
            {
                dto.QuantidadeEmpresas = deEmpresas.Quantidade;
            }
            var deUsuarios = usuarios.FirstOrDefault(u => u.Id == clienteFinal.Id);
            if (deUsuarios != null)
            {
                dto.QuantidadeUsuarios = deUsuarios.Quantidade;
            }
            dto.Operadores = operadores.Where(o => o.VeClienteFinal(clienteFinal.Id)).Select(o => o.Nome).ToList();
            dto.SemOperador = clienteFinal.Ativo && operadores.Count > 0 && dto.Operadores.Count == 0;
            resposta.Add(dto);
        }
        return Resultado<List<ClienteFinalDto>>.Ok(resposta);
    }

    public async Task<Resultado<ClienteFinalDto>> CriarAsync(int clienteId, NovoClienteFinalDto dados, CancellationToken cancelamento)
    {
        Resultado erro = await ConferirBpoAsync(clienteId, cancelamento);
        if (!erro.Sucesso)
        {
            return Repassar<ClienteFinalDto>(erro);
        }
        string nome = (dados.Nome ?? "").Trim();
        if (nome == "" || nome.Length > TamanhoMaximoNome)
        {
            return Resultado<ClienteFinalDto>.Invalido("Informe o nome do cliente final (até " + TamanhoMaximoNome + " caracteres).");
        }
        DestinoAlertasBpo destino = DestinoAlertasBpo.Bpo;
        if (dados.DestinoAlertas != null && !TentarLerDestino(dados.DestinoAlertas, out destino))
        {
            return Resultado<ClienteFinalDto>.Invalido(MensagemDestino);
        }
        bool emUso = await _clientesFinais.ExisteAsync(f => f.ClienteId == clienteId && f.Nome == nome, cancelamento);
        if (emUso)
        {
            return Resultado<ClienteFinalDto>.Conflito(MensagemNomeEmUso);
        }

        Resultado limite = await ConferirLimiteAsync(clienteId, cancelamento);
        if (!limite.Sucesso)
        {
            return Resultado<ClienteFinalDto>.Conflito(limite.Mensagem!);
        }

        var clienteFinal = new ClienteFinal();
        clienteFinal.ClienteId = clienteId;
        clienteFinal.Nome = nome;
        clienteFinal.DestinoAlertas = destino;
        _clientesFinais.Adicionar(clienteFinal);
        try
        {
            await _clientesFinais.SalvarAsync(cancelamento);
        }
        catch (DbUpdateException)
        {
            // Outro cadastro gravou o mesmo nome ao mesmo tempo (índice único)
            _clientesFinais.DescartarAlteracoes();
            return Resultado<ClienteFinalDto>.Conflito(MensagemNomeEmUso);
        }
        return Resultado<ClienteFinalDto>.Ok(ParaDto(clienteFinal));
    }

    /// <summary>
    /// Altera os campos preenchidos. Desativado, os usuários dele não entram mais (o token é recusado
    /// na hora) e os alertas dele param; as empresas continuam funcionando para o BPO.
    /// </summary>
    public async Task<Resultado<ClienteFinalDto>> AlterarAsync(
        int clienteId, int clienteFinalId, AlteracaoClienteFinalDto dados, CancellationToken cancelamento)
    {
        Resultado erro = await ConferirBpoAsync(clienteId, cancelamento);
        if (!erro.Sucesso)
        {
            return Repassar<ClienteFinalDto>(erro);
        }
        ClienteFinal? clienteFinal = await _clientesFinais.Consultar()
            .FirstOrDefaultAsync(f => f.Id == clienteFinalId && f.ClienteId == clienteId, cancelamento);
        if (clienteFinal == null)
        {
            return Resultado<ClienteFinalDto>.NaoEncontrado(EscopoClienteFinalService.MensagemNaoEncontrado);
        }

        if (dados.Nome != null)
        {
            string nome = dados.Nome.Trim();
            if (nome == "" || nome.Length > TamanhoMaximoNome)
            {
                return Resultado<ClienteFinalDto>.Invalido("Informe o nome do cliente final (até " + TamanhoMaximoNome + " caracteres).");
            }
            if (nome != clienteFinal.Nome)
            {
                bool emUso = await _clientesFinais.ExisteAsync(
                    f => f.ClienteId == clienteId && f.Nome == nome && f.Id != clienteFinalId, cancelamento);
                if (emUso)
                {
                    return Resultado<ClienteFinalDto>.Conflito(MensagemNomeEmUso);
                }
                clienteFinal.Nome = nome;
            }
        }
        if (dados.DestinoAlertas != null)
        {
            DestinoAlertasBpo destino;
            if (!TentarLerDestino(dados.DestinoAlertas, out destino))
            {
                return Resultado<ClienteFinalDto>.Invalido(MensagemDestino);
            }
            clienteFinal.DestinoAlertas = destino;
        }
        if (dados.Ativo.HasValue)
        {
            if (dados.Ativo.Value && !clienteFinal.Ativo)
            {
                Resultado limite = await ConferirLimiteAsync(clienteId, cancelamento);
                if (!limite.Sucesso)
                {
                    return Resultado<ClienteFinalDto>.Conflito(limite.Mensagem!);
                }
            }
            clienteFinal.Ativo = dados.Ativo.Value;
        }
        await _clientesFinais.SalvarAsync(cancelamento);
        return Resultado<ClienteFinalDto>.Ok(ParaDto(clienteFinal));
    }

    /// <summary>
    /// Liga a empresa (CNPJ) a um cliente final ativo da mesma rede, ou devolve ao BPO (nulo).
    /// Quem chama já conferiu o acesso à empresa.
    /// </summary>
    public async Task<Resultado<EmpresaDto>> VincularEmpresaAsync(
        int empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Empresa? empresa = await _empresas.Consultar()
            .Include(e => e.Cliente)
            .FirstOrDefaultAsync(e => e.Id == empresaId, cancelamento);
        if (empresa == null)
        {
            return Resultado<EmpresaDto>.NaoEncontrado(EmpresasService.MensagemNaoEncontrada);
        }
        if (empresa.Cliente == null || !empresa.Cliente.EhBpo)
        {
            return Resultado<EmpresaDto>.Invalido(MensagemNaoBpo);
        }
        if (clienteFinalId.HasValue)
        {
            int id = clienteFinalId.Value;
            int clienteId = empresa.ClienteId;
            ClienteFinal? clienteFinal = await _clientesFinais.ConsultarSomenteLeitura()
                .FirstOrDefaultAsync(f => f.Id == id && f.ClienteId == clienteId, cancelamento);
            if (clienteFinal == null)
            {
                return Resultado<EmpresaDto>.NaoEncontrado(EscopoClienteFinalService.MensagemNaoEncontrado);
            }
            if (!clienteFinal.Ativo)
            {
                return Resultado<EmpresaDto>.Invalido(MensagemInativo);
            }
        }
        empresa.ClienteFinalId = clienteFinalId;
        await _empresas.SalvarAsync(cancelamento);
        EmpresaDto dto = Mapeamentos.EmpresaMapeamento.ParaDto(empresa);
        return Resultado<EmpresaDto>.Ok(dto);
    }

    /// <summary>
    /// Quantos clientes finais e CNPJs o BPO tem ativos: a base do plano do BPO (o gateway vem depois).
    /// </summary>
    public async Task<Resultado<UsoBpoDto>> UsoAsync(int clienteId, CancellationToken cancelamento)
    {
        Resultado erro = await ConferirBpoAsync(clienteId, cancelamento);
        if (!erro.Sucesso)
        {
            return Repassar<UsoBpoDto>(erro);
        }
        Dictionary<int, UsoBpoDto> usos = await UsoDasRedesAsync(new List<int> { clienteId }, cancelamento);
        return Resultado<UsoBpoDto>.Ok(usos[clienteId]);
    }

    /// <summary>O uso de várias redes BPO de uma vez (lista de clientes do admin).</summary>
    public async Task<Dictionary<int, UsoBpoDto>> UsoDasRedesAsync(List<int> clientesIds, CancellationToken cancelamento)
    {
        var finais = await _clientesFinais.ConsultarSomenteLeitura()
            .Where(f => clientesIds.Contains(f.ClienteId) && f.Ativo)
            .Select(f => new { f.Id, f.ClienteId })
            .ToListAsync(cancelamento);
        var empresas = await _empresas.ConsultarSomenteLeitura()
            .Where(e => clientesIds.Contains(e.ClienteId) && e.Ativo)
            .Select(e => new { e.ClienteId, e.ClienteFinalId })
            .ToListAsync(cancelamento);

        var usos = new Dictionary<int, UsoBpoDto>();
        foreach (int clienteId in clientesIds)
        {
            List<int> ativos = finais.Where(f => f.ClienteId == clienteId).Select(f => f.Id).ToList();
            var daRede = empresas.Where(e => e.ClienteId == clienteId).ToList();
            var uso = new UsoBpoDto();
            uso.ClientesFinaisAtivos = ativos.Count;
            uso.CnpjsAtivos = daRede.Count;
            uso.CnpjsSemClienteFinal = daRede.Count(e => e.ClienteFinalId == null);
            uso.CnpjsDeClientesFinais = daRede.Count(e => e.ClienteFinalId.HasValue && ativos.Contains(e.ClienteFinalId.Value));
            usos[clienteId] = uso;
        }
        return usos;
    }

    public static bool TentarLerDestino(string? texto, out DestinoAlertasBpo destino)
    {
        string valor = (texto ?? "").Trim();
        if (string.Equals(valor, "Bpo", StringComparison.OrdinalIgnoreCase))
        {
            destino = DestinoAlertasBpo.Bpo;
            return true;
        }
        if (string.Equals(valor, "ClienteFinal", StringComparison.OrdinalIgnoreCase))
        {
            destino = DestinoAlertasBpo.ClienteFinal;
            return true;
        }
        if (string.Equals(valor, "Ambos", StringComparison.OrdinalIgnoreCase))
        {
            destino = DestinoAlertasBpo.Ambos;
            return true;
        }
        destino = DestinoAlertasBpo.Bpo;
        return false;
    }

    private async Task<Resultado> ConferirBpoAsync(int clienteId, CancellationToken cancelamento)
    {
        Cliente? cliente = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        if (!cliente.EhBpo)
        {
            return Resultado.Invalido(MensagemNaoBpo);
        }
        return Resultado.Ok();
    }

    private async Task<Resultado> ConferirLimiteAsync(int clienteId, CancellationToken cancelamento)
    {
        int ativos = await _clientesFinais.ConsultarSomenteLeitura().CountAsync(f => f.ClienteId == clienteId && f.Ativo, cancelamento);
        return await Cobranca.LimitesPlano.ConferirAsync(
            _clientes.ConsultarSomenteLeitura(), clienteId, Cobranca.LimitesPlano.ClientesFinais, ativos, cancelamento);
    }

    private static Resultado<T> Repassar<T>(Resultado erro)
    {
        if (erro.Tipo == TipoResultado.NaoEncontrado)
        {
            return Resultado<T>.NaoEncontrado(erro.Mensagem);
        }
        return Resultado<T>.Invalido(erro.Mensagem ?? "");
    }

    private static ClienteFinalDto ParaDto(ClienteFinal clienteFinal)
    {
        var dto = new ClienteFinalDto();
        dto.Id = clienteFinal.Id;
        dto.Nome = clienteFinal.Nome;
        dto.DestinoAlertas = clienteFinal.DestinoAlertas.ToString();
        dto.Ativo = clienteFinal.Ativo;
        return dto;
    }
}
