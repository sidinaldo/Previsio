namespace Previsio.Aplicacao.Fila;

/// <summary>Uma pendência antes de juntar as contas da mesma empresa num item só.</summary>
public class PendenciaFila
{
    public TipoItemFila Tipo { get; set; }
    public string Chave { get; set; } = "";
    public int? EmpresaId { get; set; }
    // Ordem dentro do tipo: a mais antiga primeiro
    public DateTime Data { get; set; }
    public decimal? Valor { get; set; }
    public string Titulo { get; set; } = "";
    public string Detalhe { get; set; } = "";
    public string Link { get; set; } = "";
    // O problema foi aberto neste instante (UTC): um adiamento anterior a ele era de outra ocorrência
    public DateTime? AbertaEm { get; set; }

    public bool EhConta
    {
        get { return Tipo == TipoItemFila.ContasVencidas || Tipo == TipoItemFila.ContasHoje || Tipo == TipoItemFila.ContasProximas; }
    }
}
