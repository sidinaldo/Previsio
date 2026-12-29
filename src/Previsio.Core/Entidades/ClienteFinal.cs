namespace Previsio.Core.Entidades;

/// <summary>
/// Cliente atendido por um BPO (Cliente com EhBpo). Tem as próprias empresas (CNPJs) e os próprios
/// usuários, que só enxergam os dados dessas empresas. Continua dentro da rede do BPO: a caixa de
/// e-mail, o app do ERP e as configurações gerais são do BPO.
/// </summary>
public class ClienteFinal
{
    public int Id { get; set; }

    // A rede do BPO
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }

    public string Nome { get; set; } = "";

    // Para quem vão o alerta de vencimentos e o resumo semanal com os dados deste cliente final
    public DestinoAlertasBpo DestinoAlertas { get; set; } = DestinoAlertasBpo.Bpo;

    // Categoria e forma de pagamento (nomes) das notas deste cliente final sem regra e sem histórico;
    // vazio = as da rede do BPO
    public string? CategoriaPadrao { get; set; }
    public string? FormaPagamentoPadrao { get; set; }

    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;

    public List<Empresa> Empresas { get; set; } = new List<Empresa>();
}
