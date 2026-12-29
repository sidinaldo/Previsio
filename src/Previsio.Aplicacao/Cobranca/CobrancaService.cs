using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Cobranca;
using Previsio.Core.Contratos;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Cobranca;

/// <summary>
/// Plano, assinatura no gateway (Asaas), faturas e bloqueio por cobrança de cada rede:
/// - o admin escolhe o plano e cria a assinatura; o pagador paga na página do gateway;
/// - o webhook mantém faturas e situação em dia e marca a rede como "Contratado" no primeiro pagamento;
/// - inadimplente há mais de Cobranca:DiasToleranciaInadimplencia dias, ou cancelada com o período pago
///   encerrado, a rede sai dos jobs (PeriodoTeste.Processa) e vê o aviso; os dados ficam e nada é apagado.
/// </summary>
public class CobrancaService
{
    public const string MensagemSemGateway = "A cobrança não está configurada (chaves do Asaas).";
    public const string MensagemJaTemAssinatura = "A rede já tem uma assinatura. Cancele a atual antes de criar outra.";
    public const string MensagemSemAssinatura = "A rede não tem assinatura ativa.";
    public const string MensagemPrecoZerado = "Defina o preço mensal do plano antes de criar a assinatura.";
    public const int FaturasNaTela = 12;

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<Plano> _planos;
    private readonly IRepositorio<Assinatura> _assinaturas;
    private readonly IRepositorio<Fatura> _faturas;
    private readonly IRepositorio<EventoGateway> _eventos;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<Usuario> _usuarios;
    private readonly IRepositorio<ClienteFinal> _clientesFinais;
    private readonly IGatewayCobranca _gateway;
    // Lido a cada uso: os prazos mudam na tela "Configurações do SaaS" sem reiniciar a API
    private readonly IOptionsMonitor<CobrancaOptions> _opcoes;
    private readonly TimeProvider _relogio;
    private readonly ILogger<CobrancaService> _logger;

    public CobrancaService(
        IRepositorio<Cliente> clientes,
        IRepositorio<Plano> planos,
        IRepositorio<Assinatura> assinaturas,
        IRepositorio<Fatura> faturas,
        IRepositorio<EventoGateway> eventos,
        IRepositorio<Empresa> empresas,
        IRepositorio<Usuario> usuarios,
        IRepositorio<ClienteFinal> clientesFinais,
        IGatewayCobranca gateway,
        IOptionsMonitor<CobrancaOptions> opcoes,
        TimeProvider relogio,
        ILogger<CobrancaService> logger)
    {
        _clientes = clientes;
        _planos = planos;
        _assinaturas = assinaturas;
        _faturas = faturas;
        _eventos = eventos;
        _empresas = empresas;
        _usuarios = usuarios;
        _clientesFinais = clientesFinais;
        _gateway = gateway;
        _opcoes = opcoes;
        _relogio = relogio;
        _logger = logger;
    }

    // ---------------------------------------------------------------- consulta

    public async Task<Resultado<MeuPlanoDto>> MeuPlanoAsync(int clienteId, CancellationToken cancelamento)
    {
        Cliente? cliente = await _clientes.ConsultarSomenteLeitura().Include(c => c.Plano)
            .FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<MeuPlanoDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        DateTime agora = Agora();

        var dto = new MeuPlanoDto();
        dto.ClienteId = cliente.Id;
        dto.RedeNome = cliente.Nome;
        dto.GatewayConfigurado = _gateway.Configurado;
        if (cliente.Plano != null)
        {
            dto.Plano = PlanosService.ParaDto(cliente.Plano);
        }
        dto.Contrato = PeriodoTeste.Situacao(cliente, agora);
        if (cliente.Contrato == SituacaoContrato.EmTeste && cliente.TesteTerminaEm.HasValue)
        {
            dto.TesteUltimoDia = PeriodoTeste.UltimoDia(cliente.TesteTerminaEm.Value);
        }
        dto.Bloqueio = BloqueioRede.Motivo(cliente, agora);
        dto.BloqueadaDesde = BloqueioRede.Desde(cliente, agora);
        dto.SomenteLeituraAte = SomenteLeituraAte(dto.BloqueadaDesde);
        dto.ExclusaoLiberada = dto.SomenteLeituraAte.HasValue && dto.SomenteLeituraAte.Value <= agora;

        int cnpjs = await _empresas.ConsultarSomenteLeitura().CountAsync(e => e.ClienteId == clienteId && e.Ativo, cancelamento);
        int usuarios = await _usuarios.ConsultarSomenteLeitura()
            .CountAsync(u => u.ClienteId == clienteId && u.Ativo && u.Perfil != PerfilUsuario.Admin && u.ClienteFinalId == null, cancelamento);
        int acessosFinais = await _usuarios.ConsultarSomenteLeitura()
            .CountAsync(u => u.ClienteId == clienteId && u.Ativo && u.Perfil != PerfilUsuario.Admin && u.ClienteFinalId != null, cancelamento);
        int finais = await _clientesFinais.ConsultarSomenteLeitura().CountAsync(f => f.ClienteId == clienteId && f.Ativo, cancelamento);
        dto.Uso.Add(Uso("CNPJs", cnpjs, LimitesPlano.Limite(cliente.Plano, LimitesPlano.Cnpjs)));
        dto.Uso.Add(Uso("Usuários", usuarios, LimitesPlano.Limite(cliente.Plano, LimitesPlano.Usuarios)));
        if (cliente.EhBpo)
        {
            dto.Uso.Add(Uso("Clientes finais", finais, LimitesPlano.Limite(cliente.Plano, LimitesPlano.ClientesFinais)));
            dto.Uso.Add(Uso("Acessos de clientes finais", acessosFinais, LimitesPlano.Limite(cliente.Plano, LimitesPlano.AcessosClientesFinais)));
        }
        dto.AvisoLimite = LimitesPlano.Aviso(cliente.Plano, cnpjs, usuarios, finais, acessosFinais);

        Assinatura? assinatura = await AtualAsync(clienteId, false, cancelamento);
        if (assinatura != null)
        {
            dto.Assinatura = ParaDto(assinatura);
        }
        bool temAtiva = assinatura != null && assinatura.Situacao != SituacaoAssinatura.Cancelada;
        dto.PodeCriarAssinatura = _gateway.Configurado && !temAtiva;
        dto.PodeCancelarAssinatura = _gateway.Configurado && temAtiva;
        List<Fatura> faturas = await _faturas.ConsultarSomenteLeitura()
            .Where(f => f.ClienteId == clienteId)
            .OrderByDescending(f => f.Vencimento).ThenByDescending(f => f.Id)
            .Take(FaturasNaTela)
            .ToListAsync(cancelamento);
        foreach (Fatura fatura in faturas)
        {
            dto.Faturas.Add(ParaDto(fatura));
        }
        return Resultado<MeuPlanoDto>.Ok(dto);
    }

    /// <summary>Até quando a leitura é garantida depois do bloqueio (nulo sem bloqueio).</summary>
    public DateTime? SomenteLeituraAte(DateTime? bloqueadaDesde)
    {
        if (!bloqueadaDesde.HasValue)
        {
            return null;
        }
        return bloqueadaDesde.Value.AddDays(_opcoes.CurrentValue.DiasSomenteLeituraValidos());
    }

    // ---------------------------------------------------------------- admin

    /// <summary>Plano da rede sem passar pelo gateway (contrato manual). Nulo = sem plano, sem limites.</summary>
    public async Task<Resultado<MeuPlanoDto>> DefinirPlanoAsync(int clienteId, int? planoId, CancellationToken cancelamento)
    {
        Cliente? cliente = await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<MeuPlanoDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        if (planoId.HasValue)
        {
            int id = planoId.Value;
            bool existe = await _planos.ExisteAsync(p => p.Id == id, cancelamento);
            if (!existe)
            {
                return Resultado<MeuPlanoDto>.NaoEncontrado(PlanosService.MensagemNaoEncontrado);
            }
        }
        cliente.PlanoId = planoId;
        await _clientes.SalvarAsync(cancelamento);
        return await MeuPlanoAsync(clienteId, cancelamento);
    }

    /// <summary>
    /// Cria o pagador e a assinatura mensal no gateway e passa a rede para o plano. A rede continua como
    /// está (em teste ou contratada) até o webhook confirmar o primeiro pagamento.
    /// </summary>
    public async Task<Resultado<MeuPlanoDto>> CriarAssinaturaAsync(int clienteId, NovaAssinaturaDto dados, CancellationToken cancelamento)
    {
        if (!_gateway.Configurado)
        {
            return Resultado<MeuPlanoDto>.Invalido(MensagemSemGateway);
        }
        Cliente? cliente = await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (cliente == null)
        {
            return Resultado<MeuPlanoDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        Plano? plano = await _planos.ConsultarSomenteLeitura().FirstOrDefaultAsync(p => p.Id == dados.PlanoId && p.Ativo, cancelamento);
        if (plano == null)
        {
            return Resultado<MeuPlanoDto>.NaoEncontrado(PlanosService.MensagemNaoEncontrado);
        }
        if (plano.PrecoMensal <= 0)
        {
            return Resultado<MeuPlanoDto>.Invalido(MensagemPrecoZerado);
        }
        string documento = Core.NFe.LeitorNFe.SomenteDigitos(dados.PagadorDocumento ?? "");
        if (documento.Length != 11 && documento.Length != 14)
        {
            return Resultado<MeuPlanoDto>.Invalido("Informe o CPF ou CNPJ de quem paga.");
        }
        string email = (dados.PagadorEmail ?? "").Trim();
        if (email == "" || email.Length > 200 || !email.Contains('@'))
        {
            return Resultado<MeuPlanoDto>.Invalido("Informe o e-mail de quem paga (é para onde o Asaas manda as faturas).");
        }
        Assinatura? atual = await AtualAsync(clienteId, true, cancelamento);
        if (atual != null)
        {
            return Resultado<MeuPlanoDto>.Conflito(MensagemJaTemAssinatura);
        }
        DateTime hoje = PeriodoTeste.HojeBrasil(Agora());
        DateTime vencimento = hoje;
        if (dados.PrimeiroVencimento.HasValue)
        {
            vencimento = dados.PrimeiroVencimento.Value.Date;
        }
        if (vencimento < hoje || vencimento > hoje.AddDays(60))
        {
            return Resultado<MeuPlanoDto>.Invalido("O primeiro vencimento vai de hoje até 60 dias.");
        }

        string referencia = "previsio-rede-" + clienteId;
        string clienteGateway;
        string assinaturaGateway;
        try
        {
            clienteGateway = await _gateway.CriarClienteAsync(cliente.Nome, documento, email, referencia, cancelamento);
            assinaturaGateway = await _gateway.CriarAssinaturaAsync(
                clienteGateway, plano.PrecoMensal, vencimento, "Previsio - " + plano.Nome, referencia, cancelamento);
        }
        catch (GatewayCobrancaException erro)
        {
            _logger.LogWarning(erro, "Asaas recusou a assinatura da rede {ClienteId}", clienteId);
            return Resultado<MeuPlanoDto>.Invalido(erro.Message);
        }

        var assinatura = new Assinatura();
        assinatura.ClienteId = clienteId;
        assinatura.PlanoId = plano.Id;
        assinatura.GatewayClienteId = clienteGateway;
        assinatura.GatewayAssinaturaId = assinaturaGateway;
        assinatura.Valor = plano.PrecoMensal;
        assinatura.PagadorDocumento = documento;
        assinatura.PagadorEmail = email;
        assinatura.Situacao = SituacaoAssinatura.AguardandoPagamento;
        assinatura.CriadaEm = Agora();
        _assinaturas.Adicionar(assinatura);
        cliente.PlanoId = plano.Id;
        await _assinaturas.SalvarAsync(cancelamento);
        return await MeuPlanoAsync(clienteId, cancelamento);
    }

    /// <summary>
    /// Cancela no gateway. A rede segue processando até o fim do período já pago; depois sai dos jobs.
    /// </summary>
    public async Task<Resultado<MeuPlanoDto>> CancelarAssinaturaAsync(int clienteId, CancellationToken cancelamento)
    {
        Assinatura? assinatura = await AtualAsync(clienteId, true, cancelamento, rastrear: true);
        if (assinatura == null)
        {
            return Resultado<MeuPlanoDto>.NaoEncontrado(MensagemSemAssinatura);
        }
        if (!_gateway.Configurado)
        {
            return Resultado<MeuPlanoDto>.Invalido(MensagemSemGateway);
        }
        try
        {
            await _gateway.CancelarAssinaturaAsync(assinatura.GatewayAssinaturaId, cancelamento);
        }
        catch (GatewayCobrancaException erro)
        {
            _logger.LogWarning(erro, "Asaas recusou o cancelamento da assinatura {AssinaturaId}", assinatura.Id);
            return Resultado<MeuPlanoDto>.Invalido(erro.Message);
        }
        assinatura.Situacao = SituacaoAssinatura.Cancelada;
        assinatura.CanceladaEm = Agora();
        await _assinaturas.SalvarAsync(cancelamento);
        await ReavaliarAsync(clienteId, cancelamento);
        return await MeuPlanoAsync(clienteId, cancelamento);
    }

    // ---------------------------------------------------------------- webhook

    /// <summary>
    /// Aplica um evento do gateway. O mesmo evento reenviado é ignorado; evento de assinatura que não é
    /// do Previsio é só registrado. Devolve a rede afetada (nula quando nenhuma).
    /// </summary>
    public async Task<int?> AplicarEventoAsync(EventoCobranca evento, CancellationToken cancelamento)
    {
        if (evento.Id == "")
        {
            return null;
        }
        bool repetido = await _eventos.ExisteAsync(e => e.GatewayEventoId == evento.Id, cancelamento);
        if (repetido)
        {
            return null;
        }

        Assinatura? assinatura = null;
        if (!string.IsNullOrEmpty(evento.AssinaturaGatewayId))
        {
            string id = evento.AssinaturaGatewayId;
            assinatura = await _assinaturas.Consultar().FirstOrDefaultAsync(a => a.GatewayAssinaturaId == id, cancelamento);
        }

        var registro = new EventoGateway();
        registro.GatewayEventoId = Limitar(evento.Id, 100);
        registro.Tipo = Limitar(evento.Nome, 60);
        registro.RecebidoEm = Agora();
        _eventos.Adicionar(registro);
        if (assinatura == null)
        {
            await _eventos.SalvarAsync(cancelamento);
            return null;
        }
        registro.AssinaturaId = assinatura.Id;

        Cliente cliente = (await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == assinatura.ClienteId, cancelamento))!;
        if (evento.Tipo == TipoEventoCobranca.AssinaturaCancelada)
        {
            if (assinatura.Situacao != SituacaoAssinatura.Cancelada)
            {
                assinatura.Situacao = SituacaoAssinatura.Cancelada;
                assinatura.CanceladaEm = Agora();
            }
        }
        else if (!string.IsNullOrEmpty(evento.CobrancaGatewayId) && evento.Tipo != TipoEventoCobranca.Outro)
        {
            Fatura fatura = await FaturaAsync(assinatura, evento, cancelamento);
            if (evento.Tipo == TipoEventoCobranca.FaturaPaga)
            {
                fatura.Situacao = SituacaoFatura.Paga;
                fatura.PagaEm = evento.PagaEm ?? PeriodoTeste.HojeBrasil(Agora());
                // Primeiro pagamento: a rede passa a "Contratado", sem ação manual
                if (cliente.Contrato != SituacaoContrato.Contratado)
                {
                    cliente.Contrato = SituacaoContrato.Contratado;
                }
                if (!cliente.ContratadoEm.HasValue)
                {
                    cliente.ContratadoEm = Agora();
                }
            }
            else if (evento.Tipo == TipoEventoCobranca.FaturaVencida)
            {
                if (fatura.Situacao != SituacaoFatura.Paga)
                {
                    fatura.Situacao = SituacaoFatura.Vencida;
                }
            }
            else if (evento.Tipo == TipoEventoCobranca.FaturaCancelada)
            {
                fatura.Situacao = SituacaoFatura.Cancelada;
            }
            else if (evento.Tipo == TipoEventoCobranca.FaturaEstornada)
            {
                fatura.Situacao = SituacaoFatura.Estornada;
            }
            fatura.AtualizadaEm = Agora();
            await _faturas.SalvarAsync(cancelamento);
            await RecalcularAsync(assinatura, cancelamento);
        }
        await _assinaturas.SalvarAsync(cancelamento);
        await ReavaliarAsync(assinatura.ClienteId, cancelamento);
        return assinatura.ClienteId;
    }

    // ---------------------------------------------------------------- bloqueio

    /// <summary>
    /// Confere o bloqueio por cobrança das redes com assinatura (todas, ou só uma): bloqueia a
    /// inadimplente além da tolerância e a cancelada com o período pago encerrado; desbloqueia a
    /// que voltou a ficar em dia. Devolve quantas mudaram.
    /// </summary>
    public async Task<int> ReavaliarAsync(int? clienteId, CancellationToken cancelamento)
    {
        IQueryable<Assinatura> consulta = _assinaturas.ConsultarSomenteLeitura();
        if (clienteId.HasValue)
        {
            int id = clienteId.Value;
            consulta = consulta.Where(a => a.ClienteId == id);
        }
        List<Assinatura> todas = await consulta.ToListAsync(cancelamento);
        List<int> redes = todas.Select(a => a.ClienteId).Distinct().ToList();
        List<Cliente> clientes = await _clientes.Consultar().Where(c => redes.Contains(c.Id)).ToListAsync(cancelamento);

        DateTime agora = Agora();
        DateTime hoje = PeriodoTeste.HojeBrasil(agora);
        int mudaram = 0;
        foreach (Cliente cliente in clientes)
        {
            Assinatura atual = todas.Where(a => a.ClienteId == cliente.Id).OrderByDescending(a => a.CriadaEm).ThenByDescending(a => a.Id).First();
            string? motivo = MotivoDoBloqueio(atual, hoje, _opcoes.CurrentValue.DiasToleranciaValidos());
            if (motivo != null)
            {
                if (!cliente.CobrancaBloqueadaEm.HasValue || cliente.CobrancaBloqueioMotivo != motivo)
                {
                    if (!cliente.CobrancaBloqueadaEm.HasValue)
                    {
                        cliente.CobrancaBloqueadaEm = agora;
                    }
                    cliente.CobrancaBloqueioMotivo = motivo;
                    mudaram++;
                    _logger.LogWarning("Rede {ClienteId} bloqueada pela cobrança: {Motivo}", cliente.Id, motivo);
                }
            }
            else if (cliente.CobrancaBloqueadaEm.HasValue)
            {
                cliente.CobrancaBloqueadaEm = null;
                cliente.CobrancaBloqueioMotivo = null;
                mudaram++;
                _logger.LogInformation("Rede {ClienteId} desbloqueada pela cobrança", cliente.Id);
            }
        }
        await _clientes.SalvarAsync(cancelamento);
        return mudaram;
    }

    /// <summary>
    /// Inadimplente há mais de "tolerancia" dias (contando do vencimento) ou cancelada com o período
    /// pago encerrado (o dia de Brasília chegou ao "pago até"); nulo quando a rede pode ser processada.
    /// </summary>
    public static string? MotivoDoBloqueio(Assinatura assinatura, DateTime hojeBrasil, int tolerancia)
    {
        if (assinatura.Situacao == SituacaoAssinatura.Inadimplente && assinatura.InadimplenteDesde.HasValue
            && assinatura.InadimplenteDesde.Value.Date.AddDays(tolerancia) < hojeBrasil)
        {
            return BloqueioRede.MotivoInadimplente;
        }
        if (assinatura.Situacao == SituacaoAssinatura.Cancelada && assinatura.PagaAte.HasValue && assinatura.PagaAte.Value.Date <= hojeBrasil)
        {
            return BloqueioRede.MotivoCancelada;
        }
        return null;
    }

    /// <summary>
    /// Situação da assinatura a partir das faturas: vencida sem pagar = inadimplente (desde o vencimento
    /// mais antigo); senão, alguma paga = ativa. Período pago = vencimento da última paga + 1 mês.
    /// </summary>
    public static void Recalcular(Assinatura assinatura, List<Fatura> faturas)
    {
        List<Fatura> pagas = faturas.Where(f => f.Situacao == SituacaoFatura.Paga).ToList();
        assinatura.PagaAte = null;
        if (pagas.Count > 0)
        {
            assinatura.PagaAte = pagas.Max(f => f.Vencimento).AddMonths(1);
        }
        if (assinatura.Situacao == SituacaoAssinatura.Cancelada)
        {
            return;
        }
        List<Fatura> vencidas = faturas.Where(f => f.Situacao == SituacaoFatura.Vencida).ToList();
        if (vencidas.Count > 0)
        {
            assinatura.Situacao = SituacaoAssinatura.Inadimplente;
            assinatura.InadimplenteDesde = vencidas.Min(f => f.Vencimento);
            return;
        }
        assinatura.InadimplenteDesde = null;
        if (pagas.Count > 0)
        {
            assinatura.Situacao = SituacaoAssinatura.Ativa;
        }
        else
        {
            assinatura.Situacao = SituacaoAssinatura.AguardandoPagamento;
        }
    }

    private async Task RecalcularAsync(Assinatura assinatura, CancellationToken cancelamento)
    {
        List<Fatura> faturas = await _faturas.Consultar().Where(f => f.AssinaturaId == assinatura.Id).ToListAsync(cancelamento);
        Recalcular(assinatura, faturas);
    }

    private async Task<Fatura> FaturaAsync(Assinatura assinatura, EventoCobranca evento, CancellationToken cancelamento)
    {
        string id = evento.CobrancaGatewayId!;
        Fatura? fatura = await _faturas.Consultar().FirstOrDefaultAsync(f => f.GatewayCobrancaId == id, cancelamento);
        if (fatura == null)
        {
            fatura = new Fatura();
            fatura.AssinaturaId = assinatura.Id;
            fatura.ClienteId = assinatura.ClienteId;
            fatura.GatewayCobrancaId = Limitar(id, 100);
            _faturas.Adicionar(fatura);
        }
        if (evento.Valor.HasValue)
        {
            fatura.Valor = evento.Valor.Value;
        }
        if (evento.Vencimento.HasValue)
        {
            fatura.Vencimento = evento.Vencimento.Value.Date;
        }
        if (!string.IsNullOrEmpty(evento.LinkPagamento))
        {
            fatura.LinkPagamento = Limitar(evento.LinkPagamento, 500);
        }
        return fatura;
    }

    // A assinatura atual: a não cancelada (ou, sem ela e "soNaoCancelada" falso, a última)
    private async Task<Assinatura?> AtualAsync(int clienteId, bool soNaoCancelada, CancellationToken cancelamento, bool rastrear = false)
    {
        IQueryable<Assinatura> consulta;
        if (rastrear)
        {
            consulta = _assinaturas.Consultar();
        }
        else
        {
            consulta = _assinaturas.ConsultarSomenteLeitura();
        }
        consulta = consulta.Include(a => a.Plano).Where(a => a.ClienteId == clienteId);
        Assinatura? ativa = await consulta.Where(a => a.Situacao != SituacaoAssinatura.Cancelada)
            .OrderByDescending(a => a.CriadaEm).ThenByDescending(a => a.Id).FirstOrDefaultAsync(cancelamento);
        if (ativa != null || soNaoCancelada)
        {
            return ativa;
        }
        return await consulta.OrderByDescending(a => a.CriadaEm).ThenByDescending(a => a.Id).FirstOrDefaultAsync(cancelamento);
    }

    private static UsoPlanoDto Uso(string nome, int usados, int? limite)
    {
        var uso = new UsoPlanoDto();
        uso.Nome = nome;
        uso.Usados = usados;
        uso.Limite = limite;
        uso.AcimaDoLimite = limite.HasValue && usados > limite.Value;
        uso.NoLimite = limite.HasValue && usados >= limite.Value;
        return uso;
    }

    private static AssinaturaDto ParaDto(Assinatura assinatura)
    {
        var dto = new AssinaturaDto();
        dto.Id = assinatura.Id;
        if (assinatura.Plano != null)
        {
            dto.PlanoNome = assinatura.Plano.Nome;
        }
        dto.Valor = assinatura.Valor;
        dto.Situacao = assinatura.Situacao.ToString();
        dto.SituacaoTexto = TextoSituacao(assinatura.Situacao);
        dto.InadimplenteDesde = assinatura.InadimplenteDesde;
        dto.PagaAte = assinatura.PagaAte;
        dto.CriadaEm = assinatura.CriadaEm;
        dto.CanceladaEm = assinatura.CanceladaEm;
        dto.PagadorEmail = assinatura.PagadorEmail;
        return dto;
    }

    private static FaturaDto ParaDto(Fatura fatura)
    {
        var dto = new FaturaDto();
        dto.Id = fatura.Id;
        dto.Valor = fatura.Valor;
        dto.Vencimento = fatura.Vencimento;
        dto.Situacao = fatura.Situacao.ToString();
        dto.SituacaoTexto = TextoSituacao(fatura.Situacao);
        dto.PagaEm = fatura.PagaEm;
        if (fatura.Situacao == SituacaoFatura.Pendente || fatura.Situacao == SituacaoFatura.Vencida)
        {
            dto.LinkPagamento = fatura.LinkPagamento;
        }
        return dto;
    }

    public static string TextoSituacao(SituacaoAssinatura situacao)
    {
        if (situacao == SituacaoAssinatura.Ativa)
        {
            return "Em dia";
        }
        if (situacao == SituacaoAssinatura.Inadimplente)
        {
            return "Inadimplente";
        }
        if (situacao == SituacaoAssinatura.Cancelada)
        {
            return "Cancelada";
        }
        return "Aguardando o 1º pagamento";
    }

    public static string TextoSituacao(SituacaoFatura situacao)
    {
        if (situacao == SituacaoFatura.Paga)
        {
            return "Paga";
        }
        if (situacao == SituacaoFatura.Vencida)
        {
            return "Vencida";
        }
        if (situacao == SituacaoFatura.Cancelada)
        {
            return "Cancelada";
        }
        if (situacao == SituacaoFatura.Estornada)
        {
            return "Estornada";
        }
        return "Em aberto";
    }

    private static string Limitar(string texto, int tamanho)
    {
        if (texto.Length <= tamanho)
        {
            return texto;
        }
        return texto.Substring(0, tamanho);
    }

    private DateTime Agora()
    {
        return _relogio.GetUtcNow().UtcDateTime;
    }
}
