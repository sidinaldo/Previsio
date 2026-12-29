namespace Previsio.Core.Entidades;

/// <summary>
/// Pendência da fila do dia adiada pela equipe do BPO: fica fora da fila até a data. Vale para a equipe toda.
/// </summary>
public class AdiamentoFila
{
    public int Id { get; set; }
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }

    // Empresa da pendência; nula quando é da rede toda (caixa de e-mail da rede, nota de CNPJ não cadastrado)
    public int? EmpresaId { get; set; }

    // A mesma chave do aviso ("nota:12", "bling:3") ou "conta:empresa:idNoErp" (cada conta é adiada por si:
    // uma conta nova da mesma empresa aparece na fila)
    public string Chave { get; set; } = "";

    // Dia (Brasília) em que volta para a fila
    public DateTime Ate { get; set; }
    public string Motivo { get; set; } = "";
    public int? PorId { get; set; }
    public string Por { get; set; } = "";
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
