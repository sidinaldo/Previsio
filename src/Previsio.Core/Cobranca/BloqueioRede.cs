using Previsio.Core.Contratos;
using Previsio.Core.Entidades;

namespace Previsio.Core.Cobranca;

/// <summary>
/// Por que e desde quando uma rede parou de ser processada: teste grátis encerrado ou cobrança
/// (inadimplente além da tolerância, ou assinatura cancelada com o período pago encerrado).
/// A rede bloqueada continua com os dados e o acesso de leitura; nada é apagado automaticamente.
/// </summary>
public static class BloqueioRede
{
    public const string MotivoTesteEncerrado = "TesteEncerrado";
    public const string MotivoInadimplente = "Inadimplente";
    public const string MotivoCancelada = "Cancelada";

    /// <summary>Motivo do bloqueio, ou nulo quando a rede está sendo processada.</summary>
    public static string? Motivo(Cliente cliente, DateTime agoraUtc)
    {
        if (cliente.CobrancaBloqueadaEm.HasValue)
        {
            return cliente.CobrancaBloqueioMotivo ?? MotivoInadimplente;
        }
        if (PeriodoTeste.Encerrado(cliente, agoraUtc))
        {
            return MotivoTesteEncerrado;
        }
        return null;
    }

    /// <summary>Desde quando a rede está bloqueada (UTC); nulo quando não está.</summary>
    public static DateTime? Desde(Cliente cliente, DateTime agoraUtc)
    {
        if (cliente.CobrancaBloqueadaEm.HasValue)
        {
            return cliente.CobrancaBloqueadaEm.Value;
        }
        if (PeriodoTeste.Encerrado(cliente, agoraUtc))
        {
            return cliente.TesteTerminaEm;
        }
        return null;
    }
}
