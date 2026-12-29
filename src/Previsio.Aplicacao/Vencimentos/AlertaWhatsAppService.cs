using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.FormasPagamento;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.WhatsApp;
using Previsio.Core.Abstracoes;
using Previsio.Core.Comum;
using Previsio.Core.Contratos;
using Previsio.Core.Entidades;
using Previsio.Core.WhatsApp;

namespace Previsio.Aplicacao.Vencimentos;

/// <summary>
/// Alerta de vencimentos por WhatsApp: o mesmo conteúdo do e-mail diário (contas a pagar em aberto
/// que vencem hoje e amanhã, "precisa pagar × sai sozinho", lembrete das vencidas e o link do painel)
/// mais os vencimentos de "antecedência" dias à frente (3 ou 7). Canal a mais: o e-mail não muda.
/// Só na hora escolhida pela rede (a mesma do e-mail), nunca fora dela; uma mensagem por usuário por dia.
/// </summary>
public class AlertaWhatsAppService
{
    public const string MensagemNaoConfigurado = "O envio por WhatsApp não está configurado (Administração › Configurações do SaaS).";
    public const string MensagemSemTelefone = "Cadastre o seu WhatsApp e autorize o envio em Configurações para receber o teste.";
    public const string MensagemFalhaEnvio = "Não consegui enviar pelo WhatsApp. Confira o número e tente de novo.";

    private static readonly CultureInfo Brasil = new CultureInfo("pt-BR");

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<Usuario> _usuarios;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<ContaPagarSincronizada> _contasPagar;
    private readonly IRepositorio<FormaPagamento> _formas;
    private readonly EnvioWhatsAppService _envio;
    private readonly IEnvioWhatsApp _whatsapp;
    private readonly IConfiguration _configuracao;
    private readonly TimeProvider _relogio;
    private readonly ILogger<AlertaWhatsAppService> _logger;
    private readonly AlertaVencimentosOptions _opcoes;
    private readonly FormasPagamentoOptions _opcoesFormas;

    private readonly IEscopoDados? _escopo;

    public AlertaWhatsAppService(
        IRepositorio<Cliente> clientes,
        IRepositorio<Usuario> usuarios,
        IRepositorio<Empresa> empresas,
        IRepositorio<ContaPagarSincronizada> contasPagar,
        IRepositorio<FormaPagamento> formas,
        EnvioWhatsAppService envio,
        IEnvioWhatsApp whatsapp,
        IConfiguration configuracao,
        TimeProvider relogio,
        ILogger<AlertaWhatsAppService> logger,
        IOptions<AlertaVencimentosOptions> opcoes,
        IOptions<FormasPagamentoOptions> opcoesFormas,
        IEscopoDados? escopo = null)
    {
        _escopo = escopo;
        _clientes = clientes;
        _usuarios = usuarios;
        _empresas = empresas;
        _contasPagar = contasPagar;
        _formas = formas;
        _envio = envio;
        _whatsapp = whatsapp;
        _configuracao = configuracao;
        _relogio = relogio;
        _logger = logger;
        _opcoes = opcoes.Value;
        _opcoesFormas = opcoesFormas.Value;
    }

    /// <summary>
    /// De hora em hora: as redes com o WhatsApp ligado cuja hora é agora. Uma rede com problema não
    /// impede as outras; sem o provedor configurado, não faz nada.
    /// </summary>
    public async Task EnviarDevidosAsync(CancellationToken cancelamento)
    {
        if (!_whatsapp.Configurado)
        {
            return;
        }
        DateTime agoraUtc = _relogio.GetUtcNow().UtcDateTime;
        DateTime agoraLocal = TimeZoneInfo.ConvertTimeFromUtc(agoraUtc, RelogioBrasil.Fuso);
        DateTime hoje = agoraLocal.Date;

        List<int> redes = await _clientes.ConsultarSomenteLeitura().Where(PeriodoTeste.Processa(agoraUtc)).Select(c => c.Id).ToListAsync(cancelamento);
        // Só na hora escolhida: o WhatsApp não manda atrasado, nem de madrugada
        List<Cliente> clientes = await _clientes.ConsultarSomenteLeitura()
            .Where(c => redes.Contains(c.Id) && c.WhatsAppAlertaAtivo && c.AlertaVencimentosHora == agoraLocal.Hour)
            .ToListAsync(cancelamento);

        foreach (Cliente cliente in clientes)
        {
            try
            {
                List<Usuario> destinatarios = await DestinatariosWhatsApp.Da(_usuarios.ConsultarSomenteLeitura(), cliente.Id)
                    .Include(u => u.Carteira)
                    .OrderBy(u => u.Id)
                    .ToListAsync(cancelamento);
                if (destinatarios.Count == 0)
                {
                    continue;
                }
                string? texto = await MontarTextoAsync(cliente, hoje, cancelamento);
                if (texto == null)
                {
                    continue;
                }
                foreach (Usuario usuario in destinatarios)
                {
                    string? doUsuario = texto;
                    if (cliente.EhBpo && usuario.SoCarteira)
                    {
                        // Só os clientes finais da carteira dele: o filtro do banco recorta tudo
                        using (EscopoDadosOpcional.Carteira(_escopo, usuario))
                        {
                            doUsuario = await MontarTextoAsync(cliente, hoje, cancelamento);
                        }
                    }
                    if (doUsuario == null)
                    {
                        continue;
                    }
                    await _envio.EnviarAsync(cliente.Id, usuario, TipoEnvioWhatsApp.Vencimentos, hoje, doUsuario, cancelamento);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception erro)
            {
                _logger.LogError(erro, "Falha no alerta de vencimentos por WhatsApp da rede {ClienteId}", cliente.Id);
            }
        }

        // Clientes finais dos BPOs: cada um com os próprios dados, na hora dele (sem uma própria, a do BPO)
        List<ClienteFinal> finais = await _clientes.ConsultarSomenteLeitura()
            .Where(c => redes.Contains(c.Id) && c.EhBpo)
            .SelectMany(c => c.ClientesFinais)
            .Include(f => f.Cliente)
            .Where(f => f.Ativo && f.WhatsAppAlertaAtivo
                && (f.DestinoAlertas == DestinoAlertasBpo.ClienteFinal || f.DestinoAlertas == DestinoAlertasBpo.Ambos)
                && (f.AlertaVencimentosHora ?? f.Cliente!.AlertaVencimentosHora) == agoraLocal.Hour)
            .OrderBy(f => f.Id)
            .ToListAsync(cancelamento);
        foreach (ClienteFinal clienteFinal in finais)
        {
            try
            {
                await EnviarAoClienteFinalAsync(clienteFinal, hoje, cancelamento);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception erro)
            {
                _logger.LogError(erro, "Falha no alerta de vencimentos por WhatsApp do cliente final {ClienteFinalId}", clienteFinal.Id);
            }
        }
    }

    private async Task EnviarAoClienteFinalAsync(ClienteFinal clienteFinal, DateTime hoje, CancellationToken cancelamento)
    {
        List<Usuario> destinatarios = await DestinatariosWhatsApp
            .DoClienteFinal(_usuarios.ConsultarSomenteLeitura(), clienteFinal.ClienteId, clienteFinal.Id)
            .OrderBy(u => u.Id)
            .ToListAsync(cancelamento);
        if (destinatarios.Count == 0)
        {
            return;
        }
        string? texto = await MontarTextoAsync(clienteFinal.Cliente!, hoje, clienteFinal, cancelamento);
        if (texto == null)
        {
            return;
        }
        foreach (Usuario usuario in destinatarios)
        {
            await _envio.EnviarAsync(clienteFinal.ClienteId, usuario, TipoEnvioWhatsApp.Vencimentos, hoje, texto, cancelamento);
        }
    }

    /// <summary>
    /// Manda o alerta de hoje agora, só para quem clicou (precisa do WhatsApp cadastrado e autorizado).
    /// Não conta como o envio do dia.
    /// </summary>
    public async Task<Resultado> EnviarTesteAsync(int clienteId, int usuarioId, CancellationToken cancelamento)
    {
        if (!_whatsapp.Configurado)
        {
            return Resultado.Invalido(MensagemNaoConfigurado);
        }
        Cliente? cliente = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        Usuario? usuario = await _usuarios.ConsultarSomenteLeitura().FirstOrDefaultAsync(u => u.Id == usuarioId, cancelamento);
        if (usuario == null)
        {
            return Resultado.NaoEncontrado(null);
        }
        if (string.IsNullOrWhiteSpace(usuario.WhatsAppTelefone) || !usuario.WhatsAppOptIn)
        {
            return Resultado.Invalido(MensagemSemTelefone);
        }

        DateTime hoje = TimeZoneInfo.ConvertTimeFromUtc(_relogio.GetUtcNow().UtcDateTime, RelogioBrasil.Fuso).Date;
        string? texto = await MontarTextoAsync(cliente, hoje, cancelamento);
        if (texto == null)
        {
            return Resultado.Invalido(AlertaVencimentosService.MensagemNadaParaAvisar);
        }
        try
        {
            await _whatsapp.EnviarTextoAsync(usuario.WhatsAppTelefone, texto.Replace("{nome}", usuario.Nome), cancelamento);
        }
        catch (OperationCanceledException erro)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            _logger.LogError(erro, "WhatsApp de teste da rede {ClienteId} sem resposta", clienteId);
            return Resultado.Invalido(MensagemFalhaEnvio);
        }
        catch (Exception erro)
        {
            _logger.LogError(erro, "Falha no WhatsApp de teste da rede {ClienteId}", clienteId);
            return Resultado.Invalido(MensagemFalhaEnvio);
        }
        return Resultado.Ok();
    }

    /// <summary>
    /// O texto do dia (com "{nome}" no lugar do nome); nulo quando não há nada a avisar.
    /// </summary>
    public Task<string?> MontarTextoAsync(Cliente cliente, DateTime hoje, CancellationToken cancelamento)
    {
        return MontarTextoAsync(cliente, hoje, null, cancelamento);
    }

    /// <summary>Como acima, só com as empresas do cliente final, com o nome e a antecedência dele.</summary>
    public async Task<string?> MontarTextoAsync(Cliente cliente, DateTime hoje, ClienteFinal? clienteFinal, CancellationToken cancelamento)
    {
        int? clienteFinalId = clienteFinal?.Id;
        string nome = clienteFinal?.Nome ?? cliente.Nome;
        int antecedencia = clienteFinal?.WhatsAppAntecedenciaDias ?? cliente.WhatsAppAntecedenciaDias;
        IQueryable<Empresa> consultaEmpresas = _empresas.ConsultarSomenteLeitura()
            .Where(e => e.ClienteId == cliente.Id && e.Ativo);
        var empresas = await Bpo.FiltroClienteFinal.Empresas(consultaEmpresas, clienteFinalId)
            .Select(e => new { e.Id, e.Nome })
            .ToListAsync(cancelamento);
        List<int> ids = empresas.Select(e => e.Id).ToList();

        List<int> dias = AntecedenciaWhatsApp.DiasAvisados(antecedencia);
        DateTime ultimoDia = hoje.AddDays(dias.Max());
        List<ContaPagarSincronizada> proximas = await ContasEmAberto.Das(_contasPagar.ConsultarSomenteLeitura(), ids)
            .Where(c => c.Vencimento >= hoje && c.Vencimento <= ultimoDia)
            .ToListAsync(cancelamento);
        List<ContaPagarSincronizada> vencidas = await ContasEmAberto.Vencidas(_contasPagar.ConsultarSomenteLeitura(), ids, hoje, cliente.AvisoVencidasDias)
            .ToListAsync(cancelamento);

        var porDia = new List<(int Dias, List<ContaPagarSincronizada> Contas)>();
        foreach (int diasAFrente in dias)
        {
            DateTime data = hoje.AddDays(diasAFrente);
            porDia.Add((diasAFrente, proximas.Where(c => c.Vencimento.Date == data).OrderByDescending(c => c.Valor).ToList()));
        }
        if (porDia.All(d => d.Contas.Count == 0) && vencidas.Count == 0)
        {
            return null;
        }

        List<FormaPagamento> formasDaRede = await _formas.ConsultarSomenteLeitura()
            .Where(f => ids.Contains(f.EmpresaId))
            .ToListAsync(cancelamento);
        var formas = new FormasDasContas(formasDaRede, _opcoesFormas.GruposSaiSozinhoValidos());
        Dictionary<int, string> nomes = empresas.ToDictionary(e => e.Id, e => e.Nome);
        string urlFront = (_configuracao["Front:Url"] ?? "http://localhost:4200/#").TrimEnd('/');
        int maximo = _opcoes.MaximoContasPorBlocoValido();

        var texto = new StringBuilder();
        texto.Append("*Previsio* · Vencimentos · " + nome + " · " + hoje.ToString("dd/MM/yyyy", Brasil) + "\n\n");
        texto.Append("Olá, {nome}.\n");
        foreach (var dia in porDia)
        {
            Bloco(texto, TituloDoDia(dia.Dias, hoje), dia.Contas, nomes, formas,
                Bpo.DestinatariosBpo.ComClienteFinal(AlertaVencimentosService.LinkDoDia(urlFront, hoje.AddDays(dia.Dias)), clienteFinalId), maximo);
        }
        if (vencidas.Count > 0)
        {
            texto.Append("\n⚠️ *Atenção:* " + Quantidade(vencidas.Count, "conta vencida", "contas vencidas") + " em aberto no Bling, somando "
                + ModeloEmailResumo.Dinheiro(vencidas.Sum(c => c.Valor)) + ". Pague ou dê baixa no Bling.\n");
            texto.Append("Ver as vencidas: " + Bpo.DestinatariosBpo.ComClienteFinal(AlertaVencimentosService.LinkVencidas(urlFront), clienteFinalId) + "\n");
        }
        texto.Append("\nAbrir o painel: " + Bpo.DestinatariosBpo.ComClienteFinal(urlFront + "/pages/painel", clienteFinalId));
        return texto.ToString();
    }

    public static string TituloDoDia(int diasAFrente, DateTime hoje)
    {
        if (diasAFrente == 0)
        {
            return "Vencem hoje";
        }
        if (diasAFrente == 1)
        {
            return "Vencem amanhã";
        }
        return "Vencem em " + diasAFrente + " dias (" + hoje.AddDays(diasAFrente).ToString("dd/MM", Brasil) + ")";
    }

    // Mesmo bloco do e-mail, em texto: total, por loja (com mais de uma), precisa pagar × sai sozinho,
    // até "maximo" contas e o link filtrado
    private static void Bloco(
        StringBuilder texto, string titulo, List<ContaPagarSincronizada> contas, Dictionary<int, string> empresas,
        FormasDasContas formas, string link, int maximo)
    {
        if (contas.Count == 0)
        {
            return;
        }
        texto.Append("\n*" + titulo + ": " + ModeloEmailResumo.Dinheiro(contas.Sum(c => c.Valor)) + "* ("
            + Quantidade(contas.Count, "conta", "contas") + ")\n");

        var porLoja = new List<string>();
        foreach (var grupo in contas.GroupBy(c => c.EmpresaId).OrderBy(g => NomeDaLoja(empresas, g.Key)))
        {
            porLoja.Add(NomeDaLoja(empresas, grupo.Key) + " " + ModeloEmailResumo.Dinheiro(grupo.Sum(c => c.Valor)));
        }
        if (porLoja.Count > 1)
        {
            texto.Append("Por loja: " + string.Join(" · ", porLoja) + "\n");
        }
        List<ContaPagarSincronizada> sozinhas = contas.Where(c => formas.SaiSozinho(c)).ToList();
        if (sozinhas.Count > 0)
        {
            decimal aPagar = contas.Sum(c => c.Valor) - sozinhas.Sum(c => c.Valor);
            texto.Append("Precisa pagar " + ModeloEmailResumo.Dinheiro(aPagar) + " · Sai sozinho da conta (débito automático) "
                + ModeloEmailResumo.Dinheiro(sozinhas.Sum(c => c.Valor)) + "\n");
        }
        foreach (ContaPagarSincronizada conta in contas.Take(maximo))
        {
            string fornecedor = string.IsNullOrWhiteSpace(conta.FornecedorNome) ? "Fornecedor não identificado" : conta.FornecedorNome!;
            texto.Append("- " + fornecedor + " · " + NomeDaLoja(empresas, conta.EmpresaId) + " · " + formas.Nome(conta) + " · "
                + ModeloEmailResumo.Dinheiro(conta.Valor) + "\n");
        }
        if (contas.Count > maximo)
        {
            texto.Append("e mais " + Quantidade(contas.Count - maximo, "conta", "contas") + "\n");
        }
        texto.Append("Ver no Previsio: " + link + "\n");
    }

    private static string NomeDaLoja(Dictionary<int, string> empresas, int empresaId)
    {
        if (empresas.ContainsKey(empresaId))
        {
            return empresas[empresaId];
        }
        return "";
    }

    private static string Quantidade(int quantidade, string singular, string plural)
    {
        if (quantidade == 1)
        {
            return "1 " + singular;
        }
        return quantidade + " " + plural;
    }
}
