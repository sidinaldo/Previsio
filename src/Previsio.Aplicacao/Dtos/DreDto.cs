namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// DRE simples pelo regime de vencimento: o que foi pago (despesas, por categoria) e recebido
/// (receitas) das contas que vencem no período, consolidado da rede e por empresa.
/// Conta em aberto, parcialmente paga, devolvida ou cancelada não entra.
/// </summary>
public class DreDto
{
    public string RedeNome { get; set; } = "";
    // Rede BPO: só deste cliente final
    public string? ClienteFinalNome { get; set; }
    // Filtro por uma empresa (nulo = todas as do recorte)
    public int? EmpresaId { get; set; }
    public DateTime GeradoEm { get; set; }
    public DateTime De { get; set; }
    public DateTime Ate { get; set; }
    // Primeiro dia de cada mês do período, na ordem das colunas
    public List<DateTime> Meses { get; set; } = new List<DateTime>();
    // Falso quando a rede desligou o fluxo de caixa: o DRE só tem o lado das despesas
    public bool MostrarReceitas { get; set; }
    public BlocoDreDto Consolidado { get; set; } = new BlocoDreDto();
    public List<EmpresaDreDto> Empresas { get; set; } = new List<EmpresaDreDto>();
}
