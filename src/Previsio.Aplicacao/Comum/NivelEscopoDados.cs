namespace Previsio.Aplicacao.Comum;

/// <summary>Um escopo declarado com UsarSistema (Sistema) ou UsarRede (ClienteId).</summary>
internal sealed class NivelEscopoDados
{
    public NivelEscopoDados(bool sistema, int? clienteId)
    {
        Sistema = sistema;
        ClienteId = clienteId;
    }

    public bool Sistema { get; }
    public int? ClienteId { get; }
}
