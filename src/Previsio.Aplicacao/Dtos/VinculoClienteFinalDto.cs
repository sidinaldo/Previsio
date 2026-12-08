namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Cliente final dono da empresa (CNPJ). Nulo = volta a ser do próprio BPO ("Sem cliente final").
/// </summary>
public class VinculoClienteFinalDto
{
    public int? ClienteFinalId { get; set; }
}
