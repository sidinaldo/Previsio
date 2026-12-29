using Previsio.Core.Abstracoes;

namespace Previsio.Aplicacao.Comum;

/// <summary>
/// Para os serviços e controllers que recebem o escopo como parâmetro opcional (os testes antigos
/// montam sem ele): sem escopo, os blocos de sistema e de rede não fazem nada.
/// </summary>
public static class EscopoDadosOpcional
{
    public static IDisposable Sistema(IEscopoDados? escopo)
    {
        if (escopo == null)
        {
            return new SaidaEscopoDados(() => { });
        }
        return escopo.UsarSistema();
    }

    /// <summary>
    /// A rede inteira até o Dispose, para conferências (limite do plano, CNPJ, avisos) que não podem ser
    /// recortadas pela carteira de quem está logado.
    /// </summary>
    public static IDisposable Rede(IEscopoDados? escopo, int clienteId)
    {
        if (escopo == null)
        {
            return new SaidaEscopoDados(() => { });
        }
        return escopo.UsarRede(clienteId);
    }

    /// <summary>
    /// Só o que a pessoa da carteira vê. Sem escopo não há como recortar: falha em vez de mostrar tudo.
    /// </summary>
    public static IDisposable Carteira(IEscopoDados? escopo, Previsio.Core.Entidades.Usuario usuario)
    {
        if (escopo == null || !usuario.ClienteId.HasValue)
        {
            throw new InvalidOperationException("Sem escopo de dados para recortar pela carteira.");
        }
        return escopo.UsarCarteira(usuario.ClienteId.Value, usuario.Carteira.Select(c => c.ClienteFinalId).ToList());
    }
}
