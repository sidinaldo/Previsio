namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// Resposta da entrada da caixa do Previsio pelo Email Worker: o que aconteceu com o e-mail.
/// </summary>
public class EntradaCaixaPrevisioDto
{
    // "lido" (foi para a rede do código), "sem-codigo" ou "rede-parada" (não viram nota, contam na Saúde)
    public string Resultado { get; set; } = "";
}
