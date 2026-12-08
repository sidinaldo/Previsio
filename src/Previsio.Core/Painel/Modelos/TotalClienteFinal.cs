namespace Previsio.Core.Painel.Modelos;

/// <summary>
/// Painel consolidado do BPO: os números de um cliente final, sem somar com os de outro.
/// </summary>
public class TotalClienteFinal
{
    // 0 = as empresas do BPO ainda sem cliente final
    public int ClienteFinalId { get; set; }
    public string Nome { get; set; } = "";
    public bool Ativo { get; set; }
    public int QuantidadeEmpresas { get; set; }
    public decimal TotalPeriodo { get; set; }
    public int QuantidadeContas { get; set; }
    public decimal TotalSemanaAtual { get; set; }
    public decimal TotalVencidas { get; set; }
    public int QuantidadeVencidas { get; set; }
    public int NotasPendentes { get; set; }
    public decimal ValorNotasPendentes { get; set; }
    public decimal TotalPrecisaPagar { get; set; }
}
