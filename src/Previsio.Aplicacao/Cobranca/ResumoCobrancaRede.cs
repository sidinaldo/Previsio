using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Cobranca;

/// <summary>
/// Completa o ClienteDto com o que a faixa do painel mostra sobre plano e cobrança: nome do plano,
/// até quando a leitura é garantida depois do bloqueio, se o admin já pode excluir e o aviso de uso
/// acima do limite. Só calcula; não muda nada.
/// </summary>
public class ResumoCobrancaRede
{
    private readonly IRepositorio<Plano> _planos;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<Usuario> _usuarios;
    private readonly IRepositorio<ClienteFinal> _clientesFinais;
    private readonly IOptionsMonitor<CobrancaOptions> _opcoes;

    public ResumoCobrancaRede(
        IRepositorio<Plano> planos,
        IRepositorio<Empresa> empresas,
        IRepositorio<Usuario> usuarios,
        IRepositorio<ClienteFinal> clientesFinais,
        IOptionsMonitor<CobrancaOptions> opcoes)
    {
        _planos = planos;
        _empresas = empresas;
        _usuarios = usuarios;
        _clientesFinais = clientesFinais;
        _opcoes = opcoes;
    }

    public async Task CompletarAsync(List<ClienteDto> redes, DateTime agoraUtc, CancellationToken cancelamento)
    {
        if (redes.Count == 0)
        {
            return;
        }
        List<int> ids = redes.Select(r => r.Id).ToList();
        List<Plano> planos = await _planos.ConsultarSomenteLeitura().ToListAsync(cancelamento);
        var cnpjs = await _empresas.ConsultarSomenteLeitura()
            .Where(e => ids.Contains(e.ClienteId) && e.Ativo)
            .GroupBy(e => e.ClienteId).Select(g => new { ClienteId = g.Key, Total = g.Count() })
            .ToListAsync(cancelamento);
        var usuarios = await _usuarios.ConsultarSomenteLeitura()
            .Where(u => u.ClienteId.HasValue && ids.Contains(u.ClienteId.Value) && u.Ativo && u.Perfil != PerfilUsuario.Admin)
            .GroupBy(u => new { ClienteId = u.ClienteId!.Value, DeClienteFinal = u.ClienteFinalId != null })
            .Select(g => new { g.Key.ClienteId, g.Key.DeClienteFinal, Total = g.Count() })
            .ToListAsync(cancelamento);
        var finais = await _clientesFinais.ConsultarSomenteLeitura()
            .Where(f => ids.Contains(f.ClienteId) && f.Ativo)
            .GroupBy(f => f.ClienteId).Select(g => new { ClienteId = g.Key, Total = g.Count() })
            .ToListAsync(cancelamento);

        foreach (ClienteDto rede in redes)
        {
            Plano? plano = null;
            if (rede.PlanoId.HasValue)
            {
                plano = planos.FirstOrDefault(p => p.Id == rede.PlanoId.Value);
            }
            if (plano != null)
            {
                rede.PlanoNome = plano.Nome;
            }
            if (rede.BloqueadaDesde.HasValue && rede.Bloqueio != null)
            {
                rede.SomenteLeituraAte = rede.BloqueadaDesde.Value.AddDays(_opcoes.CurrentValue.DiasSomenteLeituraValidos());
                rede.ExclusaoLiberada = rede.SomenteLeituraAte.Value <= agoraUtc;
            }
            int totalCnpjs = cnpjs.Where(c => c.ClienteId == rede.Id).Select(c => c.Total).FirstOrDefault();
            int totalUsuarios = usuarios.Where(c => c.ClienteId == rede.Id && !c.DeClienteFinal).Select(c => c.Total).FirstOrDefault();
            int totalAcessosFinais = usuarios.Where(c => c.ClienteId == rede.Id && c.DeClienteFinal).Select(c => c.Total).FirstOrDefault();
            int totalFinais = finais.Where(c => c.ClienteId == rede.Id).Select(c => c.Total).FirstOrDefault();
            rede.AvisoLimite = LimitesPlano.Aviso(plano, totalCnpjs, totalUsuarios, totalFinais, totalAcessosFinais);
        }
    }
}
