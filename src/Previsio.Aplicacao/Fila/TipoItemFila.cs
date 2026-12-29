namespace Previsio.Aplicacao.Fila;

/// <summary>Tipos de pendência da fila do dia, na ordem em que aparecem.</summary>
public enum TipoItemFila
{
    // Trava o resto: Bling desconectado, caixa de e-mail com erro, SEFAZ parada, WhatsApp sem entregar
    Conexoes = 0,
    ContasVencidas = 1,
    ContasHoje = 2,
    // Fora do Bling e que o Previsio não resolve sozinho, inclusive as que chegaram só em PDF
    Notas = 3,
    ContasProximas = 4,
    CertificadoVencendo = 5
}
