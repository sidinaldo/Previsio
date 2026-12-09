namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Assinatura mensal no gateway para a rede (só o admin). O pagador escolhe Pix, boleto ou cartão
/// na página da fatura; o Previsio não recebe dados de cartão.
/// </summary>
public class NovaAssinaturaDto
{
    public int PlanoId { get; set; }
    // CPF ou CNPJ de quem paga (só números ou com máscara)
    public string PagadorDocumento { get; set; } = "";
    public string PagadorEmail { get; set; } = "";
    // Primeiro vencimento (padrão: hoje)
    public DateTime? PrimeiroVencimento { get; set; }
}
