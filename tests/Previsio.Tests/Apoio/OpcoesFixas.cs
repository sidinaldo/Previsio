using Microsoft.Extensions.Options;

namespace Previsio.Tests.Apoio;

/// <summary>
/// IOptionsMonitor com um valor fixo, para os serviços que leem a configuração a cada uso.
/// O teste pode trocar Valor no meio para simular a gravação da tela.
/// </summary>
public class OpcoesFixas<T> : IOptionsMonitor<T> where T : class
{
    public T Valor { get; set; }

    public OpcoesFixas(T valor)
    {
        Valor = valor;
    }

    public T CurrentValue
    {
        get { return Valor; }
    }

    public T Get(string? nome)
    {
        return Valor;
    }

    public IDisposable? OnChange(Action<T, string?> ouvinte)
    {
        return null;
    }
}
