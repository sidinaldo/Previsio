namespace Previsio.Aplicacao.Dtos;

public class NovoClienteFinalDto
{
    public string Nome { get; set; } = "";
    // "Bpo" (padrão), "ClienteFinal" ou "Ambos"
    public string? DestinoAlertas { get; set; }
}
