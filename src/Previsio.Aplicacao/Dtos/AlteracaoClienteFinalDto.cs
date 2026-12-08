namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Só os campos preenchidos são alterados. Desativar derruba na hora as sessões dos usuários do cliente final.
/// </summary>
public class AlteracaoClienteFinalDto
{
    public string? Nome { get; set; }
    public string? DestinoAlertas { get; set; }
    public bool? Ativo { get; set; }
}
