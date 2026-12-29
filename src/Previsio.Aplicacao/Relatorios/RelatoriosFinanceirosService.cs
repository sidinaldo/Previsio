using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Exportacao;
using Previsio.Core.Abstracoes;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Relatorios;

/// <summary>
/// DRE simples e realizado × previsto da rede, a partir das contas a pagar e a receber sincronizadas
/// do ERP. Mesmo período do Dossiê (padrão: o mês atual; até 366 dias), filtro opcional por empresa
/// e, na rede BPO, por cliente final. As contas são sempre as das empresas ativas da própria rede.
/// </summary>
public class RelatoriosFinanceirosService
{
    public const int LimiteMinimo = 1;
    public const int LimiteMaximo = 100;
    public const string MensagemLimite = "O limite de desvio vai de 1% a 100%.";

    private static readonly CultureInfo Brasil = new CultureInfo("pt-BR");

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<ContaPagarSincronizada> _contas;
    private readonly IRepositorio<ContaReceberSincronizada> _contasReceber;
    private readonly IRepositorio<CategoriaFinanceira> _categorias;

    public RelatoriosFinanceirosService(
        IRepositorio<Cliente> clientes,
        IRepositorio<Empresa> empresas,
        IRepositorio<ContaPagarSincronizada> contas,
        IRepositorio<ContaReceberSincronizada> contasReceber,
        IRepositorio<CategoriaFinanceira> categorias)
    {
        _clientes = clientes;
        _empresas = empresas;
        _contas = contas;
        _contasReceber = contasReceber;
        _categorias = categorias;
    }

    // O que os dois relatórios leem: as empresas do recorte e as contas que vencem no período
    private class Recorte
    {
        public Cliente Cliente { get; set; } = null!;
        public string? ClienteFinalNome { get; set; }
        public DateTime Inicio { get; set; }
        public DateTime Fim { get; set; }
        public List<Empresa> Empresas { get; set; } = new List<Empresa>();
        public List<ContaPagarSincronizada> Pagar { get; set; } = new List<ContaPagarSincronizada>();
        // Nulo quando a rede desligou o fluxo de caixa (não mostra contas a receber)
        public List<ContaReceberSincronizada>? Receber { get; set; }
        public Dictionary<string, string> Nomes { get; set; } = new Dictionary<string, string>();
    }

    public async Task<Resultado<DreDto>> DreAsync(
        int clienteId, DateTime? de, DateTime? ate, int? empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Resultado<Recorte> recorte = await CarregarAsync(clienteId, de, ate, empresaId, clienteFinalId, cancelamento);
        if (!recorte.Sucesso)
        {
            return Falha<DreDto>(recorte);
        }
        Recorte dados = recorte.Valor!;

        var dre = new DreDto();
        dre.RedeNome = dados.Cliente.Nome;
        dre.ClienteFinalNome = dados.ClienteFinalNome;
        dre.EmpresaId = empresaId;
        dre.GeradoEm = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, RelogioBrasil.Fuso);
        dre.De = dados.Inicio;
        dre.Ate = dados.Fim;
        dre.Meses = CalculoDre.Meses(dados.Inicio, dados.Fim);
        dre.MostrarReceitas = dados.Receber != null;
        dre.Consolidado = CalculoDre.Bloco(dados.Pagar, dados.Receber, dados.Nomes, dre.Meses);
        foreach (Empresa empresa in dados.Empresas)
        {
            var item = new EmpresaDreDto();
            item.EmpresaId = empresa.Id;
            item.Nome = empresa.Nome;
            item.Cnpj = empresa.Cnpj;
            List<ContaReceberSincronizada>? receberDaEmpresa = null;
            if (dados.Receber != null)
            {
                receberDaEmpresa = dados.Receber.Where(c => c.EmpresaId == empresa.Id).ToList();
            }
            item.Dre = CalculoDre.Bloco(dados.Pagar.Where(c => c.EmpresaId == empresa.Id).ToList(), receberDaEmpresa, dados.Nomes, dre.Meses);
            dre.Empresas.Add(item);
        }
        return Resultado<DreDto>.Ok(dre);
    }

    public async Task<Resultado<RealizadoPrevistoDto>> RealizadoPrevistoAsync(
        int clienteId, DateTime? de, DateTime? ate, int? empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Resultado<Recorte> recorte = await CarregarAsync(clienteId, de, ate, empresaId, clienteFinalId, cancelamento);
        if (!recorte.Sucesso)
        {
            return Falha<RealizadoPrevistoDto>(recorte);
        }
        Recorte dados = recorte.Valor!;
        int limite = dados.Cliente.LimiteDesvioPercentual;

        var relatorio = new RealizadoPrevistoDto();
        relatorio.RedeNome = dados.Cliente.Nome;
        relatorio.ClienteFinalNome = dados.ClienteFinalNome;
        relatorio.EmpresaId = empresaId;
        relatorio.GeradoEm = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, RelogioBrasil.Fuso);
        relatorio.De = dados.Inicio;
        relatorio.Ate = dados.Fim;
        relatorio.LimitePercentual = limite;
        relatorio.MostrarEntradas = dados.Receber != null;
        foreach (DateTime mes in CalculoDre.Meses(dados.Inicio, dados.Fim))
        {
            relatorio.Meses.Add(CalculoDre.RealizadoPrevisto(mes, dados.Pagar, dados.Receber, dados.Nomes, limite));
        }
        relatorio.Periodo = CalculoDre.RealizadoPrevisto(null, dados.Pagar, dados.Receber, dados.Nomes, limite);
        return Resultado<RealizadoPrevistoDto>.Ok(relatorio);
    }

    public async Task<Resultado<ArquivoExportado>> ExportarDreAsync(
        int clienteId, DateTime? de, DateTime? ate, int? empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Resultado<DreDto> dre = await DreAsync(clienteId, de, ate, empresaId, clienteFinalId, cancelamento);
        if (!dre.Sucesso)
        {
            return Falha<ArquivoExportado>(dre);
        }
        var abas = new List<PlanilhaXlsx>();
        abas.Add(PlanilhaDre.Consolidado(dre.Valor!));
        abas.Add(PlanilhaDre.PorEmpresa(dre.Valor!));
        var arquivo = new ArquivoExportado();
        arquivo.Nome = "previsio-dre-" + dre.Valor!.De.ToString("yyyy-MM-dd") + "-a-" + dre.Valor.Ate.ToString("yyyy-MM-dd") + ".xlsx";
        arquivo.Conteudo = PlanilhaXlsx.Gerar(abas);
        return Resultado<ArquivoExportado>.Ok(arquivo);
    }

    public async Task<Resultado<ArquivoExportado>> ExportarRealizadoPrevistoAsync(
        int clienteId, DateTime? de, DateTime? ate, int? empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Resultado<RealizadoPrevistoDto> relatorio = await RealizadoPrevistoAsync(clienteId, de, ate, empresaId, clienteFinalId, cancelamento);
        if (!relatorio.Sucesso)
        {
            return Falha<ArquivoExportado>(relatorio);
        }
        var abas = new List<PlanilhaXlsx>();
        abas.Add(PlanilhaDre.RealizadoPrevisto(relatorio.Valor!));
        var arquivo = new ArquivoExportado();
        arquivo.Nome = "previsio-realizado-previsto-" + relatorio.Valor!.De.ToString("yyyy-MM-dd") + "-a-"
            + relatorio.Valor.Ate.ToString("yyyy-MM-dd") + ".xlsx";
        arquivo.Conteudo = PlanilhaXlsx.Gerar(abas);
        return Resultado<ArquivoExportado>.Ok(arquivo);
    }

    public async Task<Resultado<LimiteDesvioDto>> ObterLimiteAsync(int clienteId, CancellationToken cancelamento)
    {
        Cliente? cliente = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<LimiteDesvioDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        return Resultado<LimiteDesvioDto>.Ok(new LimiteDesvioDto { Percentual = cliente.LimiteDesvioPercentual });
    }

    public async Task<Resultado<LimiteDesvioDto>> AlterarLimiteAsync(int clienteId, LimiteDesvioDto dados, CancellationToken cancelamento)
    {
        if (dados.Percentual < LimiteMinimo || dados.Percentual > LimiteMaximo)
        {
            return Resultado<LimiteDesvioDto>.Invalido(MensagemLimite);
        }
        Cliente? cliente = await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<LimiteDesvioDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        cliente.LimiteDesvioPercentual = dados.Percentual;
        await _clientes.SalvarAsync(cancelamento);
        return Resultado<LimiteDesvioDto>.Ok(new LimiteDesvioDto { Percentual = cliente.LimiteDesvioPercentual });
    }

    /// <summary>Nome do mês para títulos de coluna: "nov/2026".</summary>
    public static string NomeDoMes(DateTime mes)
    {
        return mes.ToString("MMM/yyyy", Brasil);
    }

    private async Task<Resultado<Recorte>> CarregarAsync(
        int clienteId, DateTime? de, DateTime? ate, int? empresaId, int? clienteFinalId, CancellationToken cancelamento)
    {
        DateTime hoje = RelogioBrasil.Hoje();
        DateTime inicio = new DateTime(hoje.Year, hoje.Month, 1);
        DateTime fim = inicio.AddMonths(1).AddDays(-1);
        if (de.HasValue)
        {
            inicio = de.Value.Date;
        }
        if (ate.HasValue)
        {
            fim = ate.Value.Date;
        }
        if (fim < inicio || (fim - inicio).TotalDays >= DossieService.MaximoDiasPeriodo)
        {
            return Resultado<Recorte>.Invalido(DossieService.MensagemPeriodo);
        }

        Cliente? cliente = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<Recorte>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }

        IQueryable<Empresa> consultaEmpresas = _empresas.ConsultarSomenteLeitura()
            .Where(e => e.ClienteId == clienteId && e.Ativo);
        consultaEmpresas = Bpo.FiltroClienteFinal.Empresas(consultaEmpresas, clienteFinalId);
        if (empresaId.HasValue)
        {
            int idEmpresa = empresaId.Value;
            consultaEmpresas = consultaEmpresas.Where(e => e.Id == idEmpresa);
        }
        List<Empresa> empresas = await consultaEmpresas.OrderBy(e => e.Nome).ToListAsync(cancelamento);
        if (empresaId.HasValue && empresas.Count == 0)
        {
            // Empresa de outra rede, desativada ou fora do cliente final: igual a inexistente
            return Resultado<Recorte>.NaoEncontrado(EmpresasService.MensagemNaoEncontrada);
        }
        List<int> ids = empresas.Select(e => e.Id).ToList();

        var recorte = new Recorte();
        recorte.Cliente = cliente;
        recorte.Inicio = inicio;
        recorte.Fim = fim;
        recorte.Empresas = empresas;
        recorte.ClienteFinalNome = await NomeClienteFinalAsync(clienteId, clienteFinalId, cancelamento);

        DateTime fimDoDia = fim.AddDays(1);
        recorte.Pagar = await _contas.ConsultarSomenteLeitura()
            .Where(c => ids.Contains(c.EmpresaId) && c.Vencimento >= inicio && c.Vencimento < fimDoDia)
            .ToListAsync(cancelamento);
        Contas.FluxoCaixaDasEmpresas fluxoCaixa = await Contas.FluxoCaixaDasEmpresas.DaRedeAsync(
            _clientes.ConsultarSomenteLeitura(), clienteId, cancelamento);
        List<int> comFluxo = fluxoCaixa.Empresas(empresas);
        if (comFluxo.Count > 0)
        {
            recorte.Receber = await _contasReceber.ConsultarSomenteLeitura()
                .Where(c => comFluxo.Contains(c.EmpresaId) && c.Vencimento >= inicio && c.Vencimento < fimDoDia)
                .ToListAsync(cancelamento);
        }

        var categorias = await _categorias.ConsultarSomenteLeitura()
            .Where(k => ids.Contains(k.EmpresaId))
            .Select(k => new { k.EmpresaId, k.ErpId, k.Descricao })
            .ToListAsync(cancelamento);
        foreach (var categoria in categorias)
        {
            recorte.Nomes[categoria.EmpresaId + ":" + categoria.ErpId] = categoria.Descricao;
        }
        return Resultado<Recorte>.Ok(recorte);
    }

    private async Task<string?> NomeClienteFinalAsync(int clienteId, int? clienteFinalId, CancellationToken cancelamento)
    {
        if (!clienteFinalId.HasValue)
        {
            return null;
        }
        if (clienteFinalId.Value == Bpo.FiltroClienteFinal.SemClienteFinal)
        {
            return Bpo.ClientesFinaisService.NomeSemClienteFinal;
        }
        int idFinal = clienteFinalId.Value;
        return await _clientes.ConsultarSomenteLeitura()
            .Where(c => c.Id == clienteId)
            .SelectMany(c => c.ClientesFinais)
            .Where(f => f.Id == idFinal)
            .Select(f => f.Nome)
            .FirstOrDefaultAsync(cancelamento);
    }

    private static Resultado<T> Falha<T, TOrigem>(Resultado<TOrigem> falha)
    {
        if (falha.Tipo == TipoResultado.NaoEncontrado)
        {
            return Resultado<T>.NaoEncontrado(falha.Mensagem);
        }
        return Resultado<T>.Invalido(falha.Mensagem ?? "");
    }

    private static Resultado<T> Falha<T>(Resultado<Recorte> falha)
    {
        return Falha<T, Recorte>(falha);
    }

    private static Resultado<T> Falha<T>(Resultado<DreDto> falha)
    {
        return Falha<T, DreDto>(falha);
    }

    private static Resultado<T> Falha<T>(Resultado<RealizadoPrevistoDto> falha)
    {
        return Falha<T, RealizadoPrevistoDto>(falha);
    }
}
