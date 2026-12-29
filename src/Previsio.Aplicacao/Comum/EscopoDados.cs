using System.Security.Claims;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Core.Abstracoes;

namespace Previsio.Aplicacao.Comum;

/// <summary>
/// O escopo dos dados de uma requisição ou de um job (um por escopo de injeção). Sem nada declarado,
/// vale o usuário logado, lido na hora de cada consulta; UsarSistema e UsarRede empilham e o Dispose
/// volta ao anterior.
/// </summary>
public class EscopoDados : IEscopoDados
{
    private readonly Func<ClaimsPrincipal?> _usuario;
    private readonly List<NivelEscopoDados> _pilha = new List<NivelEscopoDados>();

    public EscopoDados(Func<ClaimsPrincipal?> usuario)
    {
        _usuario = usuario;
    }

    /// <summary>Sem usuário: não vê nada até declarar (o que um job ou rota anônima tem).</summary>
    public static EscopoDados SemUsuario()
    {
        return new EscopoDados(() => null);
    }

    public bool VeTodasAsRedes
    {
        get
        {
            NivelEscopoDados? declarado = Atual();
            if (declarado != null)
            {
                return declarado.Sistema;
            }
            ClaimsPrincipal? usuario = _usuario();
            if (usuario == null || usuario.Identity == null || !usuario.Identity.IsAuthenticated)
            {
                return false;
            }
            return usuario.EhAdmin();
        }
    }

    public int? ClienteId
    {
        get
        {
            NivelEscopoDados? declarado = Atual();
            if (declarado != null)
            {
                return declarado.ClienteId;
            }
            ClaimsPrincipal? usuario = _usuario();
            if (usuario == null || usuario.Identity == null || !usuario.Identity.IsAuthenticated)
            {
                return null;
            }
            if (usuario.EhAdmin())
            {
                return null;
            }
            return usuario.ClienteId();
        }
    }

    public IReadOnlyList<int>? Carteira
    {
        get
        {
            NivelEscopoDados? declarado = Atual();
            if (declarado != null)
            {
                return declarado.Carteira;
            }
            ClaimsPrincipal? usuario = _usuario();
            if (usuario == null || !usuario.SoCarteira())
            {
                return null;
            }
            return usuario.Carteira();
        }
    }

    public IDisposable UsarSistema()
    {
        return Empilhar(new NivelEscopoDados(true, null));
    }

    public IDisposable UsarRede(int clienteId)
    {
        return Empilhar(new NivelEscopoDados(false, clienteId));
    }

    public IDisposable UsarCarteira(int clienteId, IReadOnlyList<int> clientesFinais)
    {
        return Empilhar(new NivelEscopoDados(false, clienteId, clientesFinais));
    }

    private IDisposable Empilhar(NivelEscopoDados nivel)
    {
        _pilha.Add(nivel);
        return new SaidaEscopoDados(() => Remover(nivel));
    }

    private NivelEscopoDados? Atual()
    {
        if (_pilha.Count == 0)
        {
            return null;
        }
        return _pilha[_pilha.Count - 1];
    }

    private void Remover(NivelEscopoDados nivel)
    {
        int posicao = _pilha.LastIndexOf(nivel);
        if (posicao >= 0)
        {
            _pilha.RemoveRange(posicao, _pilha.Count - posicao);
        }
    }
}
