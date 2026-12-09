using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Cobranca;
using Previsio.Core.Contratos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Cobranca;

/// <summary>
/// Assinatura no Asaas e o efeito do webhook: pago vira "Contratado"; vencido vira inadimplente e,
/// passada a tolerância, a rede sai dos jobs com leitura garantida por 30 dias; cancelada processa
/// até o fim do mês pago. Nada é apagado.
/// </summary>
public class CobrancaServiceTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    // Quarta, 11/11/2026, 09h em Brasília
    private readonly RelogioDeTeste _relogio = new RelogioDeTeste();
    private readonly GatewayCobrancaDeTeste _gateway = new GatewayCobrancaDeTeste();
    private int _eventos;

    private CobrancaService Servico()
    {
        return ServicosDeTeste.Cobranca(_db, _gateway, _relogio);
    }

    private DateTime Agora
    {
        get { return _relogio.Agora.UtcDateTime; }
    }

    private void IrPara(int ano, int mes, int dia)
    {
        // 12h UTC = 9h em Brasília
        _relogio.Agora = new DateTimeOffset(ano, mes, dia, 12, 0, 0, TimeSpan.Zero);
    }

    private Plano PlanoPago()
    {
        var plano = new Plano();
        plano.Nome = "Até 3 CNPJs";
        plano.PrecoMensal = 149.90m;
        plano.LimiteCnpjs = 3;
        plano.Ativo = true;
        _db.Planos.Add(plano);
        _db.SaveChanges();
        return plano;
    }

    private Cliente RedeEmTeste()
    {
        var rede = new Cliente();
        rede.Nome = "Rede Alfa";
        rede.Contrato = SituacaoContrato.EmTeste;
        rede.TesteTerminaEm = PeriodoTeste.Termino(new DateTime(2026, 11, 11), PeriodoTeste.DiasPadrao);
        _db.Clientes.Add(rede);
        _db.SaveChanges();
        return rede;
    }

    private static NovaAssinaturaDto Dados(int planoId)
    {
        var dados = new NovaAssinaturaDto();
        dados.PlanoId = planoId;
        dados.PagadorDocumento = "11.222.333/0001-81";
        dados.PagadorEmail = "financeiro@alfa.com.br";
        return dados;
    }

    private async Task<(Cliente Rede, Assinatura Assinatura)> Assinada()
    {
        Plano plano = PlanoPago();
        Cliente rede = RedeEmTeste();
        Resultado<MeuPlanoDto> criada = await Servico().CriarAssinaturaAsync(rede.Id, Dados(plano.Id), CancellationToken.None);
        Assert.True(criada.Sucesso, criada.Mensagem);
        return (rede, _db.Assinaturas.Single(a => a.ClienteId == rede.Id));
    }

    private EventoCobranca Evento(TipoEventoCobranca tipo, string assinatura, string? cobranca, DateTime? vencimento)
    {
        _eventos++;
        var evento = new EventoCobranca();
        evento.Id = "evt_" + _eventos;
        evento.Nome = tipo.ToString();
        evento.Tipo = tipo;
        evento.AssinaturaGatewayId = assinatura;
        evento.CobrancaGatewayId = cobranca;
        evento.Valor = 149.90m;
        evento.Vencimento = vencimento;
        evento.LinkPagamento = "https://sandbox.asaas.com/i/" + cobranca;
        return evento;
    }

    private Task<int?> Aplicar(EventoCobranca evento)
    {
        return Servico().AplicarEventoAsync(evento, CancellationToken.None);
    }

    private bool Processa(int clienteId)
    {
        return _db.Clientes.Where(PeriodoTeste.Processa(Agora)).Any(c => c.Id == clienteId);
    }

    [Fact]
    public async Task Criar_assinatura_cria_pagador_e_assinatura_no_gateway_e_aplica_o_plano()
    {
        var (rede, assinatura) = await Assinada();

        Assert.Equal(2, _gateway.Chamadas.Count);
        Assert.Equal("cliente 11222333000181 financeiro@alfa.com.br previsio-rede-" + rede.Id, _gateway.Chamadas[0]);
        Assert.Equal(149.90m, _gateway.UltimoValor);
        Assert.Equal(new DateTime(2026, 11, 11), _gateway.UltimoVencimento);
        Assert.Equal(SituacaoAssinatura.AguardandoPagamento, assinatura.Situacao);
        Assert.NotNull(rede.PlanoId);
        // Continua em teste até o primeiro pagamento
        Assert.Equal(SituacaoContrato.EmTeste, rede.Contrato);
    }

    [Fact]
    public async Task Criar_assinatura_sem_chaves_do_gateway_e_invalido_e_nao_grava_nada()
    {
        _gateway.Configurado = false;
        Plano plano = PlanoPago();
        Cliente rede = RedeEmTeste();

        Resultado<MeuPlanoDto> resultado = await Servico().CriarAssinaturaAsync(rede.Id, Dados(plano.Id), CancellationToken.None);

        Assert.Equal(TipoResultado.Invalido, resultado.Tipo);
        Assert.Equal(CobrancaService.MensagemSemGateway, resultado.Mensagem);
        Assert.Empty(_db.Assinaturas);
    }

    [Fact]
    public async Task Segunda_assinatura_sem_cancelar_a_primeira_e_conflito()
    {
        var (rede, assinatura) = await Assinada();

        Resultado<MeuPlanoDto> outra = await Servico().CriarAssinaturaAsync(rede.Id, Dados(assinatura.PlanoId), CancellationToken.None);

        Assert.Equal(TipoResultado.Conflito, outra.Tipo);
    }

    [Fact]
    public async Task Erro_do_gateway_vira_mensagem_e_nao_grava_assinatura()
    {
        _gateway.Erro = "Asaas: O CPF/CNPJ informado é inválido.";
        Plano plano = PlanoPago();
        Cliente rede = RedeEmTeste();

        Resultado<MeuPlanoDto> resultado = await Servico().CriarAssinaturaAsync(rede.Id, Dados(plano.Id), CancellationToken.None);

        Assert.Equal(TipoResultado.Invalido, resultado.Tipo);
        Assert.Equal("Asaas: O CPF/CNPJ informado é inválido.", resultado.Mensagem);
        Assert.Empty(_db.Assinaturas);
        Assert.Null(rede.PlanoId);
    }

    [Fact]
    public async Task Webhook_de_pagamento_torna_a_assinatura_ativa_e_a_rede_contratada()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaCriada, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));

        int? afetada = await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));

        Assert.Equal(rede.Id, afetada);
        Assert.Equal(SituacaoAssinatura.Ativa, assinatura.Situacao);
        Assert.Equal(new DateTime(2026, 12, 11), assinatura.PagaAte);
        Assert.Equal(SituacaoContrato.Contratado, rede.Contrato);
        Assert.Equal("Contratado", PeriodoTeste.Situacao(rede, Agora));
        Assert.NotNull(rede.ContratadoEm);
        Fatura fatura = _db.Faturas.Single();
        Assert.Equal(SituacaoFatura.Paga, fatura.Situacao);
        Assert.True(Processa(rede.Id));
    }

    [Fact]
    public async Task O_mesmo_evento_reenviado_e_aplicado_uma_vez_so()
    {
        var (rede, assinatura) = await Assinada();
        EventoCobranca pago = Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11));
        await Aplicar(pago);

        int? segunda = await Aplicar(pago);

        Assert.Null(segunda);
        Assert.Single(_db.EventosGateway);
        Assert.Single(_db.Faturas);
    }

    [Fact]
    public async Task Evento_de_assinatura_que_nao_e_do_Previsio_so_e_registrado()
    {
        await Assinada();

        int? afetada = await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, "sub_de_outro_sistema", "pay_x", new DateTime(2026, 11, 11)));

        Assert.Null(afetada);
        Assert.Single(_db.EventosGateway);
        Assert.Empty(_db.Faturas);
    }

    [Fact]
    public async Task Fatura_vencida_deixa_inadimplente_mas_so_bloqueia_depois_da_tolerancia()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));

        IrPara(2026, 12, 12);
        await Aplicar(Evento(TipoEventoCobranca.FaturaVencida, assinatura.GatewayAssinaturaId, "pay_2", new DateTime(2026, 12, 11)));

        Assert.Equal(SituacaoAssinatura.Inadimplente, assinatura.Situacao);
        Assert.Equal(new DateTime(2026, 12, 11), assinatura.InadimplenteDesde);
        Assert.Null(rede.CobrancaBloqueadaEm);
        Assert.True(Processa(rede.Id));

        // 18/12 ainda está dentro dos 7 dias (vencida em 11/12)
        IrPara(2026, 12, 18);
        Assert.Equal(0, await Servico().ReavaliarAsync(null, CancellationToken.None));
        Assert.True(Processa(rede.Id));
    }

    [Fact]
    public async Task Inadimplente_alem_de_7_dias_sai_dos_jobs_ve_o_aviso_e_mantem_a_leitura_por_30_dias()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));
        await Aplicar(Evento(TipoEventoCobranca.FaturaVencida, assinatura.GatewayAssinaturaId, "pay_2", new DateTime(2026, 12, 11)));

        IrPara(2026, 12, 19);
        int mudaram = await Servico().ReavaliarAsync(null, CancellationToken.None);

        Assert.Equal(1, mudaram);
        Assert.Equal(BloqueioRede.MotivoInadimplente, rede.CobrancaBloqueioMotivo);
        Assert.False(Processa(rede.Id));
        MeuPlanoDto plano = (await Servico().MeuPlanoAsync(rede.Id, CancellationToken.None)).Valor!;
        Assert.Equal("Inadimplente", plano.Bloqueio);
        Assert.Equal(Agora.AddDays(30), plano.SomenteLeituraAte);
        Assert.False(plano.ExclusaoLiberada);
        // A fatura em aberto vem com o link de pagamento
        Assert.Contains(plano.Faturas, f => f.Situacao == "Vencida" && f.LinkPagamento == "https://sandbox.asaas.com/i/pay_2");

        // Depois dos 30 dias: o admin é avisado de que pode excluir, mas nada é apagado e o acesso continua
        IrPara(2027, 1, 19);
        MeuPlanoDto depois = (await Servico().MeuPlanoAsync(rede.Id, CancellationToken.None)).Valor!;
        Assert.True(depois.ExclusaoLiberada);
        Assert.Single(_db.Clientes);
        Assert.Equal(2, _db.Faturas.Count());
    }

    [Fact]
    public async Task Pagar_a_fatura_vencida_desbloqueia_na_hora()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaVencida, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));
        IrPara(2026, 11, 25);
        await Servico().ReavaliarAsync(null, CancellationToken.None);
        Assert.False(Processa(rede.Id));

        await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));

        Assert.Equal(SituacaoAssinatura.Ativa, assinatura.Situacao);
        Assert.Null(rede.CobrancaBloqueadaEm);
        Assert.Null(rede.CobrancaBloqueioMotivo);
        Assert.True(Processa(rede.Id));
    }

    [Fact]
    public async Task Tolerancia_vem_da_configuracao()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaVencida, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));
        var opcoes = new CobrancaOptions();
        opcoes.DiasToleranciaInadimplencia = 2;

        IrPara(2026, 11, 14);
        await ServicosDeTeste.Cobranca(_db, _gateway, _relogio, opcoes).ReavaliarAsync(rede.Id, CancellationToken.None);

        Assert.Equal(BloqueioRede.MotivoInadimplente, rede.CobrancaBloqueioMotivo);
    }

    [Fact]
    public async Task Cancelada_pelo_webhook_processa_ate_o_fim_do_mes_pago_e_depois_para()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));

        IrPara(2026, 11, 20);
        await Aplicar(Evento(TipoEventoCobranca.AssinaturaCancelada, assinatura.GatewayAssinaturaId, null, null));

        Assert.Equal(SituacaoAssinatura.Cancelada, assinatura.Situacao);
        Assert.NotNull(assinatura.CanceladaEm);
        Assert.True(Processa(rede.Id));

        IrPara(2026, 12, 11);
        await Servico().ReavaliarAsync(null, CancellationToken.None);

        Assert.Equal(BloqueioRede.MotivoCancelada, rede.CobrancaBloqueioMotivo);
        Assert.False(Processa(rede.Id));
        Assert.Single(_db.Clientes);
    }

    [Fact]
    public async Task Cancelar_pelo_admin_cancela_no_gateway_e_segue_ate_o_fim_do_periodo_pago()
    {
        var (rede, assinatura) = await Assinada();
        await Aplicar(Evento(TipoEventoCobranca.FaturaPaga, assinatura.GatewayAssinaturaId, "pay_1", new DateTime(2026, 11, 11)));

        Resultado<MeuPlanoDto> cancelada = await Servico().CancelarAssinaturaAsync(rede.Id, CancellationToken.None);

        Assert.True(cancelada.Sucesso);
        Assert.Contains("cancelar " + assinatura.GatewayAssinaturaId, _gateway.Chamadas);
        Assert.Equal("Cancelada", cancelada.Valor!.Assinatura!.Situacao);
        Assert.Equal(new DateTime(2026, 12, 11), cancelada.Valor.Assinatura.PagaAte);
        Assert.Null(cancelada.Valor.Bloqueio);
        Assert.True(Processa(rede.Id));
        // Cancelada: o admin pode criar outra, não cancelar de novo
        Assert.True(cancelada.Valor.PodeCriarAssinatura);
        Assert.False(cancelada.Valor.PodeCancelarAssinatura);
    }

    [Fact]
    public async Task Prorrogar_o_teste_reabre_o_processamento_da_rede_com_teste_vencido()
    {
        Cliente rede = RedeEmTeste();
        IrPara(2026, 11, 30);
        Assert.False(Processa(rede.Id));

        Resultado<ClienteDto> prorrogado = await ServicosDeTeste.ContratosService(_db, _relogio).ProrrogarAsync(rede.Id, 7, CancellationToken.None);

        Assert.True(prorrogado.Sucesso);
        Assert.Equal("EmTeste", prorrogado.Valor!.Contrato);
        Assert.Null(prorrogado.Valor.Bloqueio);
        Assert.True(Processa(rede.Id));
    }

    [Fact]
    public async Task Teste_vencido_aparece_como_bloqueio_com_prazo_de_leitura()
    {
        Cliente rede = RedeEmTeste();
        IrPara(2026, 11, 30);

        MeuPlanoDto plano = (await Servico().MeuPlanoAsync(rede.Id, CancellationToken.None)).Valor!;

        Assert.Equal(BloqueioRede.MotivoTesteEncerrado, plano.Bloqueio);
        Assert.Equal(rede.TesteTerminaEm, plano.BloqueadaDesde);
        Assert.Equal(rede.TesteTerminaEm!.Value.AddDays(30), plano.SomenteLeituraAte);
    }

    [Fact]
    public async Task Meu_plano_mostra_o_uso_contra_os_limites()
    {
        var (rede, _) = await Assinada();
        var empresa = new Empresa();
        empresa.ClienteId = rede.Id;
        empresa.Nome = "Matriz";
        empresa.Cnpj = "11222333000181";
        _db.Empresas.Add(empresa);
        _db.SaveChanges();

        MeuPlanoDto plano = (await Servico().MeuPlanoAsync(rede.Id, CancellationToken.None)).Valor!;

        UsoPlanoDto cnpjs = plano.Uso.Single(u => u.Nome == "CNPJs");
        Assert.Equal(1, cnpjs.Usados);
        Assert.Equal(3, cnpjs.Limite);
        Assert.False(cnpjs.NoLimite);
        Assert.Equal("Até 3 CNPJs", plano.Plano!.Nome);
        Assert.True(plano.GatewayConfigurado);
        Assert.False(plano.PodeCriarAssinatura);
        Assert.True(plano.PodeCancelarAssinatura);
        Assert.Equal("Aguardando o 1º pagamento", plano.Assinatura!.SituacaoTexto);
        // Rede comum não tem a linha de clientes finais
        Assert.DoesNotContain(plano.Uso, u => u.Nome == "Clientes finais");
    }
}
