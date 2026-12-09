using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Previsio.Core.Entidades;
using Previsio.Core.NFe;
using Previsio.Core.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Mapeamentos;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Aplicacao.Empresas;

/// <summary>
/// Empresas (CNPJs) de um cliente e o aplicativo do Bling de cada uma.
/// </summary>
public class EmpresasService
{
    public const string MensagemNaoEncontrada = "Empresa não encontrada.";

    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<Cliente> _clientes;
    private readonly AcessoEmpresaService _acesso;
    private readonly IProtetorSegredos _protetor;

    public EmpresasService(
        IRepositorio<Empresa> empresas,
        IRepositorio<Cliente> clientes,
        AcessoEmpresaService acesso,
        IProtetorSegredos protetor)
    {
        _empresas = empresas;
        _clientes = clientes;
        _acesso = acesso;
        _protetor = protetor;
    }

    public Task<List<EmpresaDto>> ListarDoClienteAsync(int clienteId, CancellationToken cancelamento)
    {
        return ListarDoClienteAsync(clienteId, null, false, cancelamento);
    }

    /// <summary>
    /// clienteFinalId: só as empresas desse cliente final do BPO (0 = as sem cliente final).
    /// somenteConsulta: para o usuário de cliente final, sem os dados de configuração.
    /// </summary>
    public async Task<List<EmpresaDto>> ListarDoClienteAsync(
        int clienteId, int? clienteFinalId, bool somenteConsulta, CancellationToken cancelamento)
    {
        IQueryable<Empresa> consulta = _empresas.ConsultarSomenteLeitura()
            .Include(e => e.Cliente)
            .Include(e => e.ClienteFinal)
            .Where(e => e.ClienteId == clienteId);
        List<Empresa> empresas = await Bpo.FiltroClienteFinal.Empresas(consulta, clienteFinalId)
            .OrderBy(e => e.Nome)
            .ToListAsync(cancelamento);

        var lista = new List<EmpresaDto>();
        foreach (Empresa empresa in empresas)
        {
            if (somenteConsulta)
            {
                lista.Add(EmpresaMapeamento.ParaConsulta(empresa));
            }
            else
            {
                lista.Add(EmpresaMapeamento.ParaDto(empresa));
            }
        }
        return lista;
    }

    public async Task<Resultado<EmpresaDto>> CriarAsync(
        int clienteId, NovaEmpresaDto dados, CancellationToken cancelamento)
    {
        Cliente? rede = await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (rede == null)
        {
            return Resultado<EmpresaDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }

        string cnpj = LeitorNFe.SomenteDigitos(dados.Cnpj);
        if (cnpj.Length != 14)
        {
            return Resultado<EmpresaDto>.Invalido("CNPJ inválido.");
        }

        bool cnpjRepetido = await _empresas.ExisteAsync(e => e.ClienteId == clienteId && e.Cnpj == cnpj, cancelamento);
        if (cnpjRepetido)
        {
            return Resultado<EmpresaDto>.Conflito("Já existe uma empresa com esse CNPJ para este cliente.");
        }

        // Limite de CNPJs do plano: só para novas empresas (as que já existem continuam)
        Resultado limite = await ConferirLimiteAsync(clienteId, cancelamento);
        if (!limite.Sucesso)
        {
            return Resultado<EmpresaDto>.Conflito(limite.Mensagem!);
        }

        var empresa = new Empresa();
        empresa.ClienteId = clienteId;
        empresa.Cliente = rede;
        empresa.Nome = dados.Nome.Trim();
        empresa.Cnpj = cnpj;

        string clientId = (dados.ErpClientId ?? "").Trim();
        string clientSecret = (dados.ErpClientSecret ?? "").Trim();
        if (clientId != "" || clientSecret != "")
        {
            if (clientId == "" || clientSecret == "")
            {
                return Resultado<EmpresaDto>.Invalido("Informe o Client ID e o Client Secret do aplicativo do Bling, ou deixe os dois vazios.");
            }
            empresa.ErpClientId = clientId;
            empresa.ErpClientSecretProtegido = _protetor.Proteger(clientSecret);
        }

        string host = (dados.ImapHost ?? "").Trim();
        if (host != "")
        {
            empresa.ImapHost = host;
            empresa.ImapUsuario = (dados.ImapUsuario ?? "").Trim();
            if (dados.ImapPorta.HasValue)
            {
                empresa.ImapPorta = dados.ImapPorta.Value;
            }
            if (dados.ImapSsl.HasValue)
            {
                empresa.ImapSsl = dados.ImapSsl.Value;
            }
            if (!string.IsNullOrEmpty(dados.ImapSenha))
            {
                empresa.ImapSenhaProtegida = _protetor.Proteger(dados.ImapSenha);
            }
        }

        _empresas.Adicionar(empresa);
        await _empresas.SalvarAsync(cancelamento);

        return Resultado<EmpresaDto>.Ok(EmpresaMapeamento.ParaDto(empresa));
    }

    /// <summary>
    /// Altera o nome, ativa/desativa a empresa e cadastra o aplicativo privado do Bling dela.
    /// O CNPJ não pode ser alterado.
    /// </summary>
    public async Task<Resultado<EmpresaDto>> AlterarAsync(
        int empresaId, AlteracaoEmpresaDto dados, ClaimsPrincipal usuario, CancellationToken cancelamento)
    {
        Empresa? empresa = await _empresas.Consultar()
            .Include(e => e.Cliente)
            .FirstOrDefaultAsync(e => e.Id == empresaId, cancelamento);
        if (empresa == null)
        {
            return Resultado<EmpresaDto>.NaoEncontrado(MensagemNaoEncontrada);
        }

        // Empresa de outro cliente responde igual a inexistente, para não revelar ids
        bool permitido = await _acesso.PodeAcessarAsync(usuario, empresaId, cancelamento);
        if (!permitido)
        {
            return Resultado<EmpresaDto>.NaoEncontrado(MensagemNaoEncontrada);
        }

        if (dados.Nome != null)
        {
            if (string.IsNullOrWhiteSpace(dados.Nome))
            {
                return Resultado<EmpresaDto>.Invalido("Informe o nome da empresa.");
            }
            empresa.Nome = dados.Nome.Trim();
        }

        if (dados.Ativo.HasValue)
        {
            if (dados.Ativo.Value && !empresa.Ativo)
            {
                // Reativar conta como um CNPJ a mais no limite do plano
                Resultado limite = await ConferirLimiteAsync(empresa.ClienteId, cancelamento);
                if (!limite.Sucesso)
                {
                    return Resultado<EmpresaDto>.Conflito(limite.Mensagem!);
                }
            }
            empresa.Ativo = dados.Ativo.Value;
        }

        string clientIdAnterior = empresa.ErpClientId ?? "";

        if (dados.ErpClientId != null)
        {
            string clientId = dados.ErpClientId.Trim();
            if (clientId == "")
            {
                // Volta a usar o aplicativo global do Previsio
                empresa.ErpClientId = null;
                empresa.ErpClientSecretProtegido = null;
            }
            else
            {
                empresa.ErpClientId = clientId;
            }
        }

        if (!string.IsNullOrWhiteSpace(dados.ErpClientSecret) && !string.IsNullOrEmpty(empresa.ErpClientId))
        {
            empresa.ErpClientSecretProtegido = _protetor.Proteger(dados.ErpClientSecret.Trim());
        }

        if (!string.IsNullOrEmpty(empresa.ErpClientId) && string.IsNullOrEmpty(empresa.ErpClientSecretProtegido))
        {
            return Resultado<EmpresaDto>.Invalido("Informe o Client Secret do aplicativo do Bling.");
        }

        AlterarEmailProprio(empresa, dados);

        // Os tokens pertencem ao aplicativo que autorizou: outro aplicativo exige conectar de novo
        if (clientIdAnterior != (empresa.ErpClientId ?? ""))
        {
            empresa.ErpAccessTokenProtegido = null;
            empresa.ErpRefreshTokenProtegido = null;
            empresa.ErpTokenExpiraEm = null;
        }

        await _empresas.SalvarAsync(cancelamento);
        return Resultado<EmpresaDto>.Ok(EmpresaMapeamento.ParaDto(empresa));
    }

    /// <summary>
    /// Caixa de e-mail própria da empresa: mesmas regras da caixa da rede.
    /// Servidor vazio remove a caixa própria.
    /// </summary>
    private void AlterarEmailProprio(Empresa empresa, AlteracaoEmpresaDto dados)
    {
        // Guardados para saber se a caixa de e-mail mudou
        string hostAnterior = empresa.ImapHost;
        string usuarioAnterior = empresa.ImapUsuario;

        if (dados.ImapHost != null)
        {
            string host = dados.ImapHost.Trim();
            if (host == "")
            {
                empresa.ImapHost = "";
                empresa.ImapUsuario = "";
                empresa.ImapSenhaProtegida = "";
            }
            else
            {
                empresa.ImapHost = host;
            }
        }

        if (empresa.ImapHost != "")
        {
            if (dados.ImapPorta.HasValue)
            {
                empresa.ImapPorta = dados.ImapPorta.Value;
            }
            if (dados.ImapSsl.HasValue)
            {
                empresa.ImapSsl = dados.ImapSsl.Value;
            }
            if (dados.ImapUsuario != null)
            {
                empresa.ImapUsuario = dados.ImapUsuario.Trim();
            }
            if (!string.IsNullOrEmpty(dados.ImapSenha))
            {
                empresa.ImapSenhaProtegida = _protetor.Proteger(dados.ImapSenha);
            }
        }

        // Outra caixa de e-mail: os UIDs da caixa anterior não valem nela
        bool trocouCaixa = !string.Equals(hostAnterior, empresa.ImapHost, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(usuarioAnterior, empresa.ImapUsuario, StringComparison.OrdinalIgnoreCase);
        if (trocouCaixa)
        {
            empresa.ImapUidValidity = null;
            empresa.ImapUltimoUid = null;
        }
    }

    private async Task<Resultado> ConferirLimiteAsync(int clienteId, CancellationToken cancelamento)
    {
        int ativas = await _empresas.ConsultarSomenteLeitura().CountAsync(e => e.ClienteId == clienteId && e.Ativo, cancelamento);
        return await Cobranca.LimitesPlano.ConferirAsync(_clientes.ConsultarSomenteLeitura(), clienteId, Cobranca.LimitesPlano.Cnpjs, ativas, cancelamento);
    }
}
