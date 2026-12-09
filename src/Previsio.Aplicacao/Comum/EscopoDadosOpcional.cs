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
}
