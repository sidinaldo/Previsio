using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.WhatsApp;

/// <summary>
/// Como foi o último dia de envios de WhatsApp de uma rede: quantas mensagens saíram, quantas
/// falharam e o último erro. "Falhando" quando nenhuma mensagem do dia foi entregue ao provedor
/// (número bloqueado ou desconectado): é o que abre o aviso no sininho e marca a tela Saúde.
/// </summary>
public class SituacaoWhatsAppRede
{
    // Quantos dias para trás olhar: depois disso o último dia já não diz como está o número
    public const int DiasConsultados = 7;

    public DateTime UltimoDia { get; set; }
    public int Enviados { get; set; }
    public int Falhas { get; set; }
    public string? UltimoErro { get; set; }
    public DateTime? UltimaFalhaEm { get; set; }
    public bool Falhando { get; set; }

    /// <summary>
    /// Situação a partir dos envios recentes da rede; nulo quando não houve envio no período.
    /// </summary>
    public static SituacaoWhatsAppRede? Do(List<EnvioWhatsApp> envios)
    {
        if (envios.Count == 0)
        {
            return null;
        }
        DateTime ultimoDia = envios.Max(e => e.Dia.Date);
        List<EnvioWhatsApp> doDia = envios.Where(e => e.Dia.Date == ultimoDia).ToList();

        var situacao = new SituacaoWhatsAppRede();
        situacao.UltimoDia = ultimoDia;
        situacao.Enviados = doDia.Count(e => e.Situacao == SituacaoEnvioWhatsApp.Enviado);
        situacao.Falhas = doDia.Count(e => e.Situacao == SituacaoEnvioWhatsApp.Falha);
        situacao.Falhando = situacao.Falhas > 0 && situacao.Enviados == 0;

        EnvioWhatsApp? ultimaFalha = doDia
            .Where(e => e.Situacao == SituacaoEnvioWhatsApp.Falha)
            .OrderByDescending(e => e.UltimaTentativaEm)
            .FirstOrDefault();
        if (ultimaFalha != null)
        {
            situacao.UltimoErro = ultimaFalha.Erro;
            situacao.UltimaFalhaEm = ultimaFalha.UltimaTentativaEm;
        }
        return situacao;
    }

    /// <summary>
    /// Os envios dos últimos dias das redes informadas (consulta, sem trazer nada ainda).
    /// </summary>
    public static IQueryable<EnvioWhatsApp> Recentes(IQueryable<EnvioWhatsApp> envios, DateTime hoje)
    {
        DateTime desde = hoje.Date.AddDays(-DiasConsultados);
        return envios.Where(e => e.Dia >= desde);
    }

    /// <summary>
    /// A rede tem algum envio por WhatsApp ligado (alerta de vencimentos ou resumo semanal),
    /// para a equipe ou para algum cliente final do BPO (precisa dos ClientesFinais carregados).
    /// </summary>
    public static bool Ligado(Cliente cliente)
    {
        if (cliente.WhatsAppAlertaAtivo || cliente.WhatsAppResumoAtivo)
        {
            return true;
        }
        return cliente.EhBpo && cliente.ClientesFinais.Any(f => f.Ativo && f.AvisaOCliente() && (f.WhatsAppAlertaAtivo || f.WhatsAppResumoAtivo));
    }
}
