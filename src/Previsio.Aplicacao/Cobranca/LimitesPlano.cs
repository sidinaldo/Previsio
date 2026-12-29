using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Comum;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Cobranca;

/// <summary>
/// Limites do plano na criação (e na reativação) de CNPJ, usuário e cliente final: acima do limite
/// responde 409 com a mensagem do plano. O que já existe acima do limite continua funcionando.
/// Rede sem plano (teste grátis) não tem limite. Na rede BPO, os usuários dos clientes finais têm o
/// próprio limite (acessos) e não ocupam as vagas da equipe.
/// </summary>
public static class LimitesPlano
{
    public const string Cnpjs = "cnpjs";
    public const string Usuarios = "usuarios";
    public const string ClientesFinais = "clientes-finais";
    public const string AcessosClientesFinais = "acessos-clientes-finais";

    /// <summary>
    /// "ativosHoje": quantos a rede já tem ativos (sem contar o que está sendo criado ou reativado).
    /// </summary>
    public static async Task<Resultado> ConferirAsync(
        IQueryable<Cliente> clientes, int clienteId, string tipo, int ativosHoje, CancellationToken cancelamento)
    {
        Plano? plano = await clientes.Where(c => c.Id == clienteId).Select(c => c.Plano).FirstOrDefaultAsync(cancelamento);
        int? limite = Limite(plano, tipo);
        if (!limite.HasValue || ativosHoje < limite.Value)
        {
            return Resultado.Ok();
        }
        return Resultado.Conflito(Mensagem(tipo, limite.Value));
    }

    public static int? Limite(Plano? plano, string tipo)
    {
        if (plano == null)
        {
            return null;
        }
        if (tipo == Cnpjs)
        {
            return plano.LimiteCnpjs;
        }
        if (tipo == Usuarios)
        {
            return plano.LimiteUsuarios;
        }
        if (tipo == AcessosClientesFinais)
        {
            return plano.LimiteAcessosClientesFinais;
        }
        return plano.LimiteClientesFinais;
    }

    /// <summary>"Seu plano permite até 3 CNPJs." (no singular quando o limite é 1).</summary>
    public static string Mensagem(string tipo, int limite)
    {
        return "Seu plano permite até " + Quantidade(tipo, limite) + ". Para incluir mais, fale com a Soft.IO para mudar de plano.";
    }

    public static string Quantidade(string tipo, int quantidade)
    {
        string singular;
        string plural;
        if (tipo == Cnpjs)
        {
            singular = "CNPJ";
            plural = "CNPJs";
        }
        else if (tipo == Usuarios)
        {
            singular = "usuário";
            plural = "usuários";
        }
        else if (tipo == AcessosClientesFinais)
        {
            singular = "acesso de cliente final";
            plural = "acessos de clientes finais";
        }
        else
        {
            singular = "cliente final";
            plural = "clientes finais";
        }
        if (quantidade == 1)
        {
            return quantidade + " " + singular;
        }
        return quantidade + " " + plural;
    }

    /// <summary>
    /// Aviso do painel quando a rede tem mais do que o plano permite (ex.: trocou para um plano menor);
    /// nulo quando está dentro dos limites.
    /// </summary>
    public static string? Aviso(Plano? plano, int cnpjs, int usuarios, int clientesFinais, int acessosClientesFinais)
    {
        var acima = new List<string>();
        AdicionarAcima(acima, Cnpjs, Limite(plano, Cnpjs), cnpjs);
        AdicionarAcima(acima, Usuarios, Limite(plano, Usuarios), usuarios);
        AdicionarAcima(acima, ClientesFinais, Limite(plano, ClientesFinais), clientesFinais);
        AdicionarAcima(acima, AcessosClientesFinais, Limite(plano, AcessosClientesFinais), acessosClientesFinais);
        if (acima.Count == 0)
        {
            return null;
        }
        return "A rede tem mais do que o plano " + plano!.Nome + " permite (" + string.Join("; ", acima)
            + "). O que já existe continua funcionando, mas novos cadastros ficam bloqueados até mudar de plano.";
    }

    private static void AdicionarAcima(List<string> acima, string tipo, int? limite, int usados)
    {
        if (limite.HasValue && usados > limite.Value)
        {
            acima.Add(Quantidade(tipo, usados) + " para até " + limite.Value);
        }
    }
}
