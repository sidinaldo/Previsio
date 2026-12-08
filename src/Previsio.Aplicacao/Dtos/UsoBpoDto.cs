namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Base da cobrança do BPO: quantos clientes finais e quantos CNPJs ele tem ativos agora.
/// </summary>
public class UsoBpoDto
{
    public int ClientesFinaisAtivos { get; set; }
    // Empresas ativas de clientes finais ativos
    public int CnpjsDeClientesFinais { get; set; }
    // Empresas ativas ainda sem cliente final (do próprio BPO)
    public int CnpjsSemClienteFinal { get; set; }
    // Todas as empresas ativas da rede (as duas acima e as de cliente final desativado)
    public int CnpjsAtivos { get; set; }
}
