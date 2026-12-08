namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Entradas × saídas em aberto dos próximos N dias, por semana, com o saldo acumulado a partir do
/// saldo inicial das empresas (zero para as que não informaram, com o aviso).
/// </summary>
public class ProjecaoCaixaDto
{
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    // A rede usa o fluxo de caixa (contas a receber); desligado, as entradas ficam zeradas
    public bool FluxoCaixaAtivo { get; set; }
    public decimal TotalEntradas { get; set; }
    public decimal TotalSaidas { get; set; }
    // Entradas - saídas do período
    public decimal Saldo { get; set; }
    // Soma dos saldos bancários informados das empresas; as sem saldo entram como zero
    public decimal SaldoInicial { get; set; }
    public bool SaldoInicialInformado { get; set; }
    public int EmpresasSemSaldoInicial { get; set; }
    // Data comum dos saldos; nula quando as datas diferem (cada empresa traz a sua) ou nenhuma informou
    public DateTime? SaldoInicialData { get; set; }
    // Nulo quando todas as empresas informaram o saldo
    public string? AvisoSaldoInicial { get; set; }
    // Saldo inicial + entradas - saídas: o saldo acumulado da última semana
    public decimal SaldoFinal { get; set; }
    // Saídas em aberto já vencidas: ficam fora da projeção, mas pesam no caixa
    public decimal SaidasVencidas { get; set; }
    public decimal EntradasVencidas { get; set; }
    public decimal MediaSaidasSemana { get; set; }
    public decimal FatorSemanaCritica { get; set; }
    public int QuantidadeCriticas { get; set; }
    // Menor saldo acumulado do horizonte e a semana em que acontece
    public decimal MenorSaldoAcumulado { get; set; }
    public DateTime? SemanaMenorSaldo { get; set; }
    // Semana em que o saldo acumulado fica negativo pela primeira vez (só com o fluxo de caixa ligado)
    public DateTime? SaldoNegativoEm { get; set; }
    public List<SemanaProjecaoDto> Semanas { get; set; } = new List<SemanaProjecaoDto>();
}
