namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Configuração dos avisos de vencimento da rede.
/// AvisoVencidasDias: dias de atraso para a conta vencida virar aviso (1 = no dia seguinte ao vencimento).
/// AlertaDiario: e-mail com as contas que vencem hoje e amanhã, na hora escolhida (0 a 23, Brasília).
/// WhatsApp: canal a mais, na mesma hora, com liga/desliga próprio e antecedência de 1, 3 ou 7 dias.
/// No PUT, os campos do WhatsApp vazios mantêm o que está gravado.
/// </summary>
public class AlertasVencimentoDto
{
    public int AvisoVencidasDias { get; set; }
    public bool AlertaDiarioAtivo { get; set; }
    public int AlertaDiarioHora { get; set; }

    public bool? WhatsAppAtivo { get; set; }
    public int? WhatsAppAntecedenciaDias { get; set; }

    // Só leitura: o servidor tem o provedor configurado e quantos usuários da rede autorizaram
    public bool WhatsAppDisponivel { get; set; }
    public int WhatsAppDestinatarios { get; set; }
}
