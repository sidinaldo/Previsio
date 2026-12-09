namespace Previsio.Core.Painel.Modelos;

public class ResumoPainel
{
    public DateTime Inicio { get; set; }
    public DateTime Fim { get; set; }
    public decimal TotalPeriodo { get; set; }
    public int QuantidadeContas { get; set; }
    public decimal TotalSemanaAtual { get; set; }
    public int NotasPendentes { get; set; }
    public decimal ValorNotasPendentes { get; set; }
    // Contas em aberto no Bling com vencimento antes de hoje (últimos 30 dias sincronizados)
    public decimal TotalVencidas { get; set; }
    public int QuantidadeVencidas { get; set; }

    // Fluxo de caixa (contas a receber do Bling). Só preenchido quando a rede usa.
    public bool FluxoCaixaAtivo { get; set; }
    public decimal TotalEntradasPeriodo { get; set; }
    public int QuantidadeContasReceber { get; set; }
    // Entradas - saídas do período (as notas fora do Bling e o a receber vencido não entram)
    public decimal SaldoPeriodo { get; set; }
    // A receber vencido e não recebido: fica fora do saldo, para cobrar
    public decimal TotalReceberVencido { get; set; }
    public int QuantidadeReceberVencido { get; set; }

    // Saldo inicial: soma dos saldos bancários informados das empresas do painel. Empresa sem saldo
    // informado entra como zero (nada é inventado) e o aviso diz isso.
    public decimal SaldoInicial { get; set; }
    // Ao menos uma empresa informou o saldo
    public bool SaldoInicialInformado { get; set; }
    public int EmpresasSemSaldoInicial { get; set; }
    // Data dos saldos quando todas as empresas informadas usam a mesma; nula quando as datas diferem
    // (cada empresa traz a sua em Empresas) ou quando nenhuma informou
    public DateTime? SaldoInicialData { get; set; }
    // Nulo quando todas as empresas informaram o saldo
    public string? AvisoSaldoInicial { get; set; }
    // Saldo inicial + entradas - saídas do período: o saldo acumulado da última semana
    public decimal SaldoAcumuladoFinal { get; set; }

    public List<TotalSemana> Semanas { get; set; } = new List<TotalSemana>();
    // Saídas do período por categoria: as maiores, Outras, Sem categoria e A conferir
    public List<TotalCategoria> Categorias { get; set; } = new List<TotalCategoria>();
    // Saídas em aberto do período por grupo de forma de pagamento, e o total do que precisa pagar × sai sozinho
    public List<TotalFormaPagamento> Formas { get; set; } = new List<TotalFormaPagamento>();
    public decimal TotalPrecisaPagar { get; set; }
    public int QuantidadePrecisaPagar { get; set; }
    public decimal TotalSaiSozinho { get; set; }
    public int QuantidadeSaiSozinho { get; set; }
    public List<TotalEmpresa> Empresas { get; set; } = new List<TotalEmpresa>();
    // As notas pendentes mais urgentes (até CalculadoraPainel.MaximoNotasParaResolver)
    public List<NotaParaResolver> NotasParaResolver { get; set; } = new List<NotaParaResolver>();

    // Modo BPO sem filtro: só os totais de cada cliente final (os campos acima ficam vazios, para
    // nunca misturar clientes). Com filtro, ou rede comum, é o painel de sempre e isto fica vazio
    public bool PorClienteFinal { get; set; }
    public List<TotalClienteFinal> ClientesFinais { get; set; } = new List<TotalClienteFinal>();
    // Com filtro: de qual cliente final é o painel
    public int? ClienteFinalId { get; set; }
    public string? ClienteFinalNome { get; set; }
}
