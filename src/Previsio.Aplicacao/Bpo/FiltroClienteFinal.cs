using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Bpo;

/// <summary>
/// Restringe as consultas às empresas de um cliente final do BPO. Nulo = sem filtro (rede comum ou o
/// BPO vendo tudo); <see cref="SemClienteFinal"/> = as empresas do BPO ainda sem cliente final.
/// O filtro sempre vem junto do filtro por rede (ClienteId) de quem chama: nunca o substitui.
/// </summary>
public static class FiltroClienteFinal
{
    public const int SemClienteFinal = 0;

    public static IQueryable<Empresa> Empresas(IQueryable<Empresa> consulta, int? clienteFinalId)
    {
        if (!clienteFinalId.HasValue)
        {
            return consulta;
        }
        if (clienteFinalId.Value == SemClienteFinal)
        {
            return consulta.Where(e => e.ClienteFinalId == null);
        }
        int id = clienteFinalId.Value;
        return consulta.Where(e => e.ClienteFinalId == id);
    }

    /// <summary>Notas: só as que já foram ligadas a uma empresa do cliente final.</summary>
    public static IQueryable<NotaFiscal> Notas(IQueryable<NotaFiscal> consulta, int? clienteFinalId)
    {
        if (!clienteFinalId.HasValue)
        {
            return consulta;
        }
        if (clienteFinalId.Value == SemClienteFinal)
        {
            return consulta.Where(n => n.EmpresaId != null && n.Empresa!.ClienteFinalId == null);
        }
        int id = clienteFinalId.Value;
        return consulta.Where(n => n.EmpresaId != null && n.Empresa!.ClienteFinalId == id);
    }

    public static IQueryable<ContaPagarSincronizada> ContasPagar(IQueryable<ContaPagarSincronizada> consulta, int? clienteFinalId)
    {
        if (!clienteFinalId.HasValue)
        {
            return consulta;
        }
        if (clienteFinalId.Value == SemClienteFinal)
        {
            return consulta.Where(c => c.Empresa!.ClienteFinalId == null);
        }
        int id = clienteFinalId.Value;
        return consulta.Where(c => c.Empresa!.ClienteFinalId == id);
    }

    public static IQueryable<ContaReceberSincronizada> ContasReceber(IQueryable<ContaReceberSincronizada> consulta, int? clienteFinalId)
    {
        if (!clienteFinalId.HasValue)
        {
            return consulta;
        }
        if (clienteFinalId.Value == SemClienteFinal)
        {
            return consulta.Where(c => c.Empresa!.ClienteFinalId == null);
        }
        int id = clienteFinalId.Value;
        return consulta.Where(c => c.Empresa!.ClienteFinalId == id);
    }
}
