namespace Previsio.Aplicacao.Dtos;

public class EmpresaDossieDto
{
    public string Nome { get; set; } = "";
    public string Cnpj { get; set; } = "";
    // Saldo bancário informado pela rede; nulo = não informado (a projeção da empresa parte de zero)
    public decimal? SaldoInicial { get; set; }
    public DateTime? SaldoInicialData { get; set; }
    public bool SaldoInicialInformado { get; set; }
    public string? AvisoSaldoInicial { get; set; }
    // Saldo inicial + a receber - a pagar no horizonte da projeção, só desta empresa
    public decimal SaldoAcumulado { get; set; }
}
