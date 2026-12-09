namespace Previsio.Aplicacao.Cobranca;

/// <summary>
/// Seção "Cobranca" do appsettings: prazos iguais para todas as redes. Fora dos limites, o padrão.
/// </summary>
public class CobrancaOptions
{
    public const string Secao = "Cobranca";
    public const int DiasToleranciaPadrao = 7;
    public const int DiasSomenteLeituraPadrao = 30;

    // Dias com fatura vencida antes de a rede sair dos jobs (1 a 60)
    public int DiasToleranciaInadimplencia { get; set; } = DiasToleranciaPadrao;
    // Dias de acesso de leitura garantido depois do bloqueio (1 a 365); depois o admin é avisado
    public int DiasSomenteLeitura { get; set; } = DiasSomenteLeituraPadrao;

    public int DiasToleranciaValidos()
    {
        if (DiasToleranciaInadimplencia < 1 || DiasToleranciaInadimplencia > 60)
        {
            return DiasToleranciaPadrao;
        }
        return DiasToleranciaInadimplencia;
    }

    public int DiasSomenteLeituraValidos()
    {
        if (DiasSomenteLeitura < 1 || DiasSomenteLeitura > 365)
        {
            return DiasSomenteLeituraPadrao;
        }
        return DiasSomenteLeitura;
    }
}
