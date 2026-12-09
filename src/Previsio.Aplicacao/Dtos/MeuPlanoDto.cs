namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Plano, uso, assinatura e faturas da rede: a tela "Meu plano" do dono e o bloco do admin.
/// </summary>
public class MeuPlanoDto
{
    public int ClienteId { get; set; }
    public string RedeNome { get; set; } = "";
    // Nulo = teste grátis, sem limites
    public PlanoDto? Plano { get; set; }
    // "Contratado", "EmTeste" ou "TesteEncerrado"
    public string Contrato { get; set; } = "";
    public DateTime? TesteUltimoDia { get; set; }
    public string? Bloqueio { get; set; }
    public DateTime? BloqueadaDesde { get; set; }
    public DateTime? SomenteLeituraAte { get; set; }
    public bool ExclusaoLiberada { get; set; }
    public List<UsoPlanoDto> Uso { get; set; } = new List<UsoPlanoDto>();
    public string? AvisoLimite { get; set; }
    // A assinatura atual (a não cancelada, ou a última cancelada); nula sem assinatura
    public AssinaturaDto? Assinatura { get; set; }
    // Últimas 12, da mais nova para a mais antiga
    public List<FaturaDto> Faturas { get; set; } = new List<FaturaDto>();
    // Gateway com as chaves configuradas (o admin só cria assinatura quando está)
    public bool GatewayConfigurado { get; set; }
    // O que o admin pode fazer agora (a tela só mostra os botões)
    public bool PodeCriarAssinatura { get; set; }
    public bool PodeCancelarAssinatura { get; set; }
}
