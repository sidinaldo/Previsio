namespace Previsio.Aplicacao.Dtos;

/// <summary>Troca o plano da rede sem passar pelo gateway (contrato manual); nulo = sem plano.</summary>
public class PlanoDaRedeDto
{
    public int? PlanoId { get; set; }
}
