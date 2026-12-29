namespace Previsio.Aplicacao.Comum;

/// <summary>Um escopo declarado com UsarSistema (Sistema) ou UsarRede (ClienteId).</summary>
internal sealed class NivelEscopoDados
{
    public NivelEscopoDados(bool sistema, int? clienteId, IReadOnlyList<int>? carteira = null)
    {
        Sistema = sistema;
        ClienteId = clienteId;
        Carteira = carteira;
    }

    public bool Sistema { get; }
    public int? ClienteId { get; }
    public IReadOnlyList<int>? Carteira { get; }
}
