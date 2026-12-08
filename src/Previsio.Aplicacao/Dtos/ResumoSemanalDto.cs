namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Configuração do resumo semanal de uma rede. Dia: 0 = domingo ... 6 = sábado; 7 = todo dia útil (segunda a sexta). Hora no horário de Brasília.
/// </summary>
public class ResumoSemanalDto
{
    public bool Ativo { get; set; }
    public int Dia { get; set; }
    public int Hora { get; set; }
    public DateTime? UltimoEnvioEm { get; set; }
    public int Destinatarios { get; set; }
    public bool WhatsAppAtivo { get; set; }
    // Só leitura: o servidor tem o provedor configurado e quantos usuários da rede autorizaram
    public bool WhatsAppDisponivel { get; set; }
    public int WhatsAppDestinatarios { get; set; }
}
