namespace Previsio.Aplicacao.Dtos;

public class AssinaturaDto
{
    public int Id { get; set; }
    public string PlanoNome { get; set; } = "";
    public decimal Valor { get; set; }
    // "AguardandoPagamento", "Ativa", "Inadimplente" ou "Cancelada"
    public string Situacao { get; set; } = "";
    // Texto da situação para a tela ("Aguardando o 1º pagamento", "Em dia", ...)
    public string SituacaoTexto { get; set; } = "";
    public DateTime? InadimplenteDesde { get; set; }
    public DateTime? PagaAte { get; set; }
    public DateTime CriadaEm { get; set; }
    public DateTime? CanceladaEm { get; set; }
    public string PagadorEmail { get; set; } = "";
}
