using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Previsio.Core.Entidades;
using Previsio.Core.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Mapeamentos;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Aplicacao.Usuarios;

/// <summary>
/// Cadastro de usuários. O admin (Soft.IO) cuida de todos; o gestor da rede,
/// só dos usuários da própria rede (Cliente ou Gestor).
/// </summary>
public class UsuariosService
{
    private const int TamanhoMaximoNome = 200;
    private const string MensagemNaoEncontrado = "Usuário não encontrado.";
    private const string MensagemEmailEmUso = "Já existe um usuário com esse e-mail.";
    public const string MensagemCarteiraPerfil = "A carteira é só para a equipe do BPO com o perfil Usuário: o gestor sempre vê todos os clientes finais.";
    public const string MensagemCarteiraVazia = "Escolha ao menos um cliente final para a carteira.";
    public const string MensagemClienteFinalPerfil = "Usuário de cliente final tem o perfil Cliente (só consulta).";

    private readonly IRepositorio<Usuario> _usuarios;
    private readonly IRepositorio<Cliente> _clientes;
    private readonly AutenticacaoService _autenticacao;

    private readonly IEscopoDados? _escopo;

    public UsuariosService(
        IRepositorio<Usuario> usuarios,
        IRepositorio<Cliente> clientes,
        AutenticacaoService autenticacao,
        IEscopoDados? escopo = null)
    {
        _escopo = escopo;
        _usuarios = usuarios;
        _clientes = clientes;
        _autenticacao = autenticacao;
    }

    public async Task<List<UsuarioDto>> ListarAsync(ClaimsPrincipal ator, int? clienteId, CancellationToken cancelamento)
    {
        // O gestor só vê a própria rede, seja qual for o filtro pedido
        if (!ator.EhAdmin())
        {
            clienteId = ator.ClienteId();
            if (!clienteId.HasValue)
            {
                return new List<UsuarioDto>();
            }
        }

        IQueryable<Usuario> consulta = _usuarios.ConsultarSomenteLeitura().Include(u => u.ClienteFinal).Include(u => u.Carteira);
        if (clienteId.HasValue)
        {
            consulta = consulta.Where(u => u.ClienteId == clienteId.Value);
        }

        List<Usuario> usuarios = await consulta
            .OrderBy(u => u.Nome)
            .ToListAsync(cancelamento);

        var lista = new List<UsuarioDto>();
        foreach (Usuario usuario in usuarios)
        {
            lista.Add(UsuarioMapeamento.ParaDto(usuario));
        }
        return lista;
    }

    public async Task<Resultado<UsuarioDto>> CriarAsync(ClaimsPrincipal ator, NovoUsuarioDto dados, CancellationToken cancelamento)
    {
        string nome = dados.Nome.Trim();
        if (nome == "" || nome.Length > TamanhoMaximoNome)
        {
            return Resultado<UsuarioDto>.Invalido("Informe o nome do usuário (até " + TamanhoMaximoNome + " caracteres).");
        }

        string email = RegrasUsuario.NormalizarEmail(dados.Email);
        if (!RegrasUsuario.EmailValido(email))
        {
            return Resultado<UsuarioDto>.Invalido("E-mail inválido.");
        }

        string? erroSenha = RegrasUsuario.ValidarSenha(dados.Senha);
        if (erroSenha != null)
        {
            return Resultado<UsuarioDto>.Invalido(erroSenha);
        }

        PerfilUsuario perfil;
        if (!Perfis.TentarLer(dados.Perfil, out perfil))
        {
            return Resultado<UsuarioDto>.Invalido(
                "Perfil deve ser " + Perfis.Cliente + ", " + Perfis.Gestor + " ou " + Perfis.Admin + ".");
        }

        int? clienteId = dados.ClienteId;
        if (!ator.EhAdmin())
        {
            if (perfil == PerfilUsuario.Admin)
            {
                return Resultado<UsuarioDto>.Invalido("O gestor cadastra só usuários da própria rede (Cliente ou Gestor).");
            }
            // O gestor sempre cadastra na própria rede
            clienteId = ator.ClienteId();
        }

        if (perfil == PerfilUsuario.Admin)
        {
            if (clienteId.HasValue)
            {
                return Resultado<UsuarioDto>.Invalido("Administrador não pertence a um cliente: deixe clienteId vazio.");
            }
        }
        else
        {
            if (!clienteId.HasValue)
            {
                return Resultado<UsuarioDto>.Invalido("Informe o clienteId do usuário.");
            }

            int idCliente = clienteId.Value;
            bool clienteExiste = await _clientes.ExisteAsync(c => c.Id == idCliente, cancelamento);
            if (!clienteExiste)
            {
                return Resultado<UsuarioDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
            }
        }

        ClienteFinal? clienteFinal = null;
        if (dados.ClienteFinalId.HasValue && dados.ClienteFinalId.Value != 0)
        {
            if (perfil != PerfilUsuario.Cliente || !clienteId.HasValue)
            {
                return Resultado<UsuarioDto>.Invalido(MensagemClienteFinalPerfil);
            }
            Resultado<ClienteFinal> busca = await ClienteFinalDaRedeAsync(clienteId.Value, dados.ClienteFinalId.Value, cancelamento);
            if (!busca.Sucesso)
            {
                return Repassar(busca);
            }
            clienteFinal = busca.Valor;
        }

        bool emailEmUso = await EmailEmUsoAsync(email, null, cancelamento);
        if (emailEmUso)
        {
            return Resultado<UsuarioDto>.Conflito(MensagemEmailEmUso);
        }

        var usuario = new Usuario();
        usuario.Nome = nome;
        usuario.Email = email;
        usuario.Perfil = perfil;
        usuario.ClienteId = clienteId;
        if (clienteFinal != null)
        {
            usuario.ClienteFinalId = clienteFinal.Id;
        }
        if (dados.SoCarteira)
        {
            Resultado carteira = await DefinirCarteiraAsync(usuario, dados.Carteira, cancelamento);
            if (!carteira.Sucesso)
            {
                return RepassarCarteira(carteira);
            }
        }
        _autenticacao.DefinirSenha(usuario, dados.Senha);

        // Limite do plano: o da equipe ou o dos acessos de clientes finais (o admin da Soft.IO não conta)
        if (clienteId.HasValue && perfil != PerfilUsuario.Admin)
        {
            Resultado limite = await ConferirLimiteAsync(clienteId.Value, clienteFinal != null, cancelamento);
            if (!limite.Sucesso)
            {
                return Resultado<UsuarioDto>.Conflito(limite.Mensagem!);
            }
        }

        _usuarios.Adicionar(usuario);

        try
        {
            await _usuarios.SalvarAsync(cancelamento);
        }
        catch (DbUpdateException)
        {
            // Outro cadastro gravou o mesmo e-mail ao mesmo tempo (índice único)
            _usuarios.DescartarAlteracoes();
            return Resultado<UsuarioDto>.Conflito(MensagemEmailEmUso);
        }

        UsuarioDto criado = UsuarioMapeamento.ParaDto(usuario);
        if (clienteFinal != null)
        {
            criado.ClienteFinalNome = clienteFinal.Nome;
        }
        return Resultado<UsuarioDto>.Ok(criado);
    }

    /// <summary>
    /// Altera nome, e-mail, perfil (Cliente ou Gestor), ativa/desativa ou redefine a senha.
    /// Desativar ou redefinir a senha derruba na hora as sessões abertas do usuário.
    /// O gestor só altera usuários da própria rede e não muda o próprio perfil nem se desativa,
    /// para a rede nunca ficar sem gestor.
    /// </summary>
    public async Task<Resultado<UsuarioDto>> AlterarAsync(
        ClaimsPrincipal ator, int usuarioId, AlteracaoUsuarioDto dados, CancellationToken cancelamento)
    {
        Usuario? usuario = await _usuarios.Consultar().Include(u => u.Carteira).FirstOrDefaultAsync(u => u.Id == usuarioId, cancelamento);
        if (usuario == null)
        {
            return Resultado<UsuarioDto>.NaoEncontrado(MensagemNaoEncontrado);
        }

        bool ehOProprio = ator.UsuarioId() == usuario.Id;
        bool eraAtivo = usuario.Ativo;
        bool eraDeClienteFinal = usuario.ClienteFinalId.HasValue;
        if (!ator.EhAdmin())
        {
            // Usuário de outra rede (ou admin) responde como se não existisse
            if (usuario.Perfil == PerfilUsuario.Admin || usuario.ClienteId != ator.ClienteId())
            {
                return Resultado<UsuarioDto>.NaoEncontrado(MensagemNaoEncontrado);
            }
        }

        if (dados.Nome != null)
        {
            string nome = dados.Nome.Trim();
            if (nome == "" || nome.Length > TamanhoMaximoNome)
            {
                return Resultado<UsuarioDto>.Invalido("Informe o nome do usuário (até " + TamanhoMaximoNome + " caracteres).");
            }
            usuario.Nome = nome;
        }

        if (dados.Email != null)
        {
            string email = RegrasUsuario.NormalizarEmail(dados.Email);
            if (!RegrasUsuario.EmailValido(email))
            {
                return Resultado<UsuarioDto>.Invalido("E-mail inválido.");
            }
            if (email != usuario.Email)
            {
                int id = usuario.Id;
                bool emailEmUso = await EmailEmUsoAsync(email, id, cancelamento);
                if (emailEmUso)
                {
                    return Resultado<UsuarioDto>.Conflito(MensagemEmailEmUso);
                }
                usuario.Email = email;
            }
        }

        if (dados.Perfil != null)
        {
            PerfilUsuario perfil;
            if (!Perfis.TentarLer(dados.Perfil, out perfil))
            {
                return Resultado<UsuarioDto>.Invalido("Perfil deve ser " + Perfis.Cliente + " ou " + Perfis.Gestor + ".");
            }
            if (perfil != usuario.Perfil)
            {
                if (perfil == PerfilUsuario.Admin || usuario.Perfil == PerfilUsuario.Admin)
                {
                    return Resultado<UsuarioDto>.Invalido("Só dá para trocar entre os perfis " + Perfis.Cliente + " e " + Perfis.Gestor + ".");
                }
                if (ehOProprio)
                {
                    return Resultado<UsuarioDto>.Invalido("Você não pode mudar o próprio perfil.");
                }
                if (perfil != PerfilUsuario.Cliente && usuario.ClienteFinalId.HasValue && dados.ClienteFinalId != 0)
                {
                    return Resultado<UsuarioDto>.Invalido(MensagemClienteFinalPerfil);
                }
                usuario.Perfil = perfil;
                // O perfil vai no token: as sessões abertas precisam entrar de novo
                AutenticacaoService.RevogarTokens(usuario);
            }
        }

        if (dados.ClienteFinalId.HasValue)
        {
            int? novo = null;
            if (dados.ClienteFinalId.Value != 0)
            {
                if (usuario.Perfil != PerfilUsuario.Cliente || !usuario.ClienteId.HasValue)
                {
                    return Resultado<UsuarioDto>.Invalido(MensagemClienteFinalPerfil);
                }
                Resultado<ClienteFinal> busca = await ClienteFinalDaRedeAsync(usuario.ClienteId.Value, dados.ClienteFinalId.Value, cancelamento);
                if (!busca.Sucesso)
                {
                    return Repassar(busca);
                }
                novo = busca.Valor!.Id;
            }
            if (novo != usuario.ClienteFinalId)
            {
                if (ehOProprio)
                {
                    return Resultado<UsuarioDto>.Invalido("Você não pode mudar o próprio cliente final.");
                }
                usuario.ClienteFinalId = novo;
                // O cliente final vai no token: as sessões abertas precisam entrar de novo
                AutenticacaoService.RevogarTokens(usuario);
            }
        }

        if (usuario.Perfil != PerfilUsuario.Cliente || usuario.ClienteFinalId.HasValue)
        {
            if (dados.SoCarteira == true)
            {
                _usuarios.DescartarAlteracoes();
                return Resultado<UsuarioDto>.Invalido(MensagemCarteiraPerfil);
            }
            // Virou gestor ou usuário de cliente final: a carteira não vale mais
            usuario.SoCarteira = false;
            usuario.Carteira.Clear();
        }
        else if (dados.SoCarteira.HasValue || dados.Carteira != null)
        {
            bool antes = usuario.SoCarteira;
            bool depois = dados.SoCarteira ?? usuario.SoCarteira;
            if (depois)
            {
                Resultado carteira = await DefinirCarteiraAsync(usuario, dados.Carteira, cancelamento);
                if (!carteira.Sucesso)
                {
                    _usuarios.DescartarAlteracoes();
                    return RepassarCarteira(carteira);
                }
            }
            else
            {
                usuario.SoCarteira = false;
                usuario.Carteira.Clear();
            }
            if (antes != depois)
            {
                // Muda o que as telas mostram: as sessões abertas precisam entrar de novo
                AutenticacaoService.RevogarTokens(usuario);
            }
        }

        if (dados.NovaSenha != null)
        {
            string? erroSenha = RegrasUsuario.ValidarSenha(dados.NovaSenha);
            if (erroSenha != null)
            {
                return Resultado<UsuarioDto>.Invalido(erroSenha);
            }
            _autenticacao.DefinirSenha(usuario, dados.NovaSenha);
        }

        if (dados.Ativo.HasValue && dados.Ativo.Value != usuario.Ativo)
        {
            if (!dados.Ativo.Value && ehOProprio)
            {
                return Resultado<UsuarioDto>.Invalido("Você não pode desativar o próprio usuário.");
            }
            usuario.Ativo = dados.Ativo.Value;
            if (!usuario.Ativo)
            {
                AutenticacaoService.RevogarTokens(usuario);
            }
        }

        // Reativar, ou trocar entre a equipe do BPO e um cliente final, ocupa uma vaga nova no limite do destino
        bool deClienteFinal = usuario.ClienteFinalId.HasValue;
        bool ocupaVagaNova = usuario.Ativo && (!eraAtivo || deClienteFinal != eraDeClienteFinal);
        if (ocupaVagaNova && usuario.ClienteId.HasValue && usuario.Perfil != PerfilUsuario.Admin)
        {
            Resultado limite = await ConferirLimiteAsync(usuario.ClienteId.Value, deClienteFinal, cancelamento);
            if (!limite.Sucesso)
            {
                _usuarios.DescartarAlteracoes();
                return Resultado<UsuarioDto>.Conflito(limite.Mensagem!);
            }
        }

        try
        {
            await _usuarios.SalvarAsync(cancelamento);
        }
        catch (DbUpdateException)
        {
            _usuarios.DescartarAlteracoes();
            return Resultado<UsuarioDto>.Conflito(MensagemEmailEmUso);
        }
        UsuarioDto alterado = UsuarioMapeamento.ParaDto(usuario);
        if (usuario.ClienteFinalId.HasValue)
        {
            int idFinal = usuario.ClienteFinalId.Value;
            alterado.ClienteFinalNome = await _clientes.ConsultarSomenteLeitura()
                .SelectMany(c => c.ClientesFinais)
                .Where(f => f.Id == idFinal)
                .Select(f => f.Nome)
                .FirstOrDefaultAsync(cancelamento);
        }
        return Resultado<UsuarioDto>.Ok(alterado);
    }

    /// <summary>
    /// Cliente final ativo da rede (que precisa estar no modo BPO) para ligar ao usuário.
    /// </summary>
    private async Task<Resultado<ClienteFinal>> ClienteFinalDaRedeAsync(int clienteId, int clienteFinalId, CancellationToken cancelamento)
    {
        bool bpo = await _clientes.ExisteAsync(c => c.Id == clienteId && c.EhBpo, cancelamento);
        if (!bpo)
        {
            return Resultado<ClienteFinal>.Invalido(Bpo.ClientesFinaisService.MensagemNaoBpo);
        }
        ClienteFinal? clienteFinal = await _clientes.ConsultarSomenteLeitura()
            .Where(c => c.Id == clienteId)
            .SelectMany(c => c.ClientesFinais)
            .FirstOrDefaultAsync(f => f.Id == clienteFinalId, cancelamento);
        if (clienteFinal == null)
        {
            return Resultado<ClienteFinal>.NaoEncontrado(Bpo.EscopoClienteFinalService.MensagemNaoEncontrado);
        }
        if (!clienteFinal.Ativo)
        {
            return Resultado<ClienteFinal>.Invalido(Bpo.ClientesFinaisService.MensagemInativo);
        }
        return Resultado<ClienteFinal>.Ok(clienteFinal);
    }

    /// <summary>
    /// Liga o acesso só à carteira, com os clientes finais informados (nulo mantém os atuais). Todos
    /// precisam ser desta rede, no modo BPO, e a carteira não pode ficar vazia.
    /// </summary>
    private async Task<Resultado> DefinirCarteiraAsync(Usuario usuario, List<int>? clientesFinais, CancellationToken cancelamento)
    {
        if (usuario.Perfil != PerfilUsuario.Cliente || usuario.ClienteFinalId.HasValue || !usuario.ClienteId.HasValue)
        {
            return Resultado.Invalido(MensagemCarteiraPerfil);
        }
        int clienteId = usuario.ClienteId.Value;
        bool bpo = await _clientes.ExisteAsync(c => c.Id == clienteId && c.EhBpo, cancelamento);
        if (!bpo)
        {
            return Resultado.Invalido(Bpo.ClientesFinaisService.MensagemNaoBpo);
        }
        List<int> ids = usuario.Carteira.Select(c => c.ClienteFinalId).ToList();
        if (clientesFinais != null)
        {
            ids = clientesFinais.Distinct().ToList();
        }
        if (ids.Count == 0)
        {
            return Resultado.Invalido(MensagemCarteiraVazia);
        }
        int existentes = await _clientes.ConsultarSomenteLeitura()
            .Where(c => c.Id == clienteId)
            .SelectMany(c => c.ClientesFinais)
            .CountAsync(f => ids.Contains(f.Id), cancelamento);
        if (existentes != ids.Count)
        {
            return Resultado.NaoEncontrado(Bpo.EscopoClienteFinalService.MensagemNaoEncontrado);
        }

        usuario.SoCarteira = true;
        usuario.Carteira.RemoveAll(c => !ids.Contains(c.ClienteFinalId));
        foreach (int id in ids)
        {
            if (!usuario.Carteira.Any(c => c.ClienteFinalId == id))
            {
                var item = new ClienteDaCarteira();
                item.UsuarioId = usuario.Id;
                item.ClienteFinalId = id;
                usuario.Carteira.Add(item);
            }
        }
        return Resultado.Ok();
    }

    private static Resultado<UsuarioDto> RepassarCarteira(Resultado erro)
    {
        if (erro.Tipo == TipoResultado.NaoEncontrado)
        {
            return Resultado<UsuarioDto>.NaoEncontrado(erro.Mensagem);
        }
        return Resultado<UsuarioDto>.Invalido(erro.Mensagem ?? "");
    }

    private static Resultado<UsuarioDto> Repassar(Resultado<ClienteFinal> erro)
    {
        if (erro.Tipo == TipoResultado.NaoEncontrado)
        {
            return Resultado<UsuarioDto>.NaoEncontrado(erro.Mensagem);
        }
        return Resultado<UsuarioDto>.Invalido(erro.Mensagem ?? "");
    }

    /// <summary>A equipe da rede e os acessos de clientes finais do BPO têm limites separados no plano.</summary>
    private async Task<Resultado> ConferirLimiteAsync(int clienteId, bool deClienteFinal, CancellationToken cancelamento)
    {
        string tipo = Cobranca.LimitesPlano.Usuarios;
        if (deClienteFinal)
        {
            tipo = Cobranca.LimitesPlano.AcessosClientesFinais;
        }
        int ativos = await _usuarios.ConsultarSomenteLeitura()
            .CountAsync(u => u.ClienteId == clienteId && u.Ativo && u.Perfil != PerfilUsuario.Admin
                && (u.ClienteFinalId != null) == deClienteFinal, cancelamento);
        return await Cobranca.LimitesPlano.ConferirAsync(_clientes.ConsultarSomenteLeitura(), clienteId, tipo, ativos, cancelamento);
    }

    // O e-mail é único no Previsio todo (login): confere em todas as redes, em modo sistema. Só devolve sim/não.
    private async Task<bool> EmailEmUsoAsync(string email, int? exceto, CancellationToken cancelamento)
    {
        using (EscopoDadosOpcional.Sistema(_escopo))
        {
            if (exceto.HasValue)
            {
                int id = exceto.Value;
                return await _usuarios.ExisteAsync(u => u.Email == email && u.Id != id, cancelamento);
            }
            return await _usuarios.ExisteAsync(u => u.Email == email, cancelamento);
        }
    }
}
