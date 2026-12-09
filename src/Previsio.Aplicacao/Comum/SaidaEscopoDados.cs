namespace Previsio.Aplicacao.Comum;

/// <summary>Fim do bloco using de um escopo declarado: volta ao escopo anterior (uma vez só).</summary>
internal sealed class SaidaEscopoDados : IDisposable
{
    private readonly Action _sair;
    private bool _saiu;

    public SaidaEscopoDados(Action sair)
    {
        _sair = sair;
    }

    public void Dispose()
    {
        if (_saiu)
        {
            return;
        }
        _saiu = true;
        _sair();
    }
}
