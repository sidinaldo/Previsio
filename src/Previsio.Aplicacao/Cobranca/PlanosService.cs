using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Cobranca;

/// <summary>
/// Cadastro de planos (só o admin da Soft.IO). Plano não é apagado: desativado, some da escolha de
/// novas redes e quem já tem continua com ele.
/// </summary>
public class PlanosService
{
    public const string MensagemNaoEncontrado = "Plano não encontrado.";
    public const string MensagemNomeEmUso = "Já existe um plano com esse nome.";

    private readonly IRepositorio<Plano> _planos;
    private readonly IRepositorio<Cliente> _clientes;

    public PlanosService(IRepositorio<Plano> planos, IRepositorio<Cliente> clientes)
    {
        _planos = planos;
        _clientes = clientes;
    }

    public async Task<List<PlanoDto>> ListarAsync(CancellationToken cancelamento)
    {
        List<Plano> planos = await _planos.ConsultarSomenteLeitura().OrderBy(p => p.PrecoMensal).ThenBy(p => p.Nome).ToListAsync(cancelamento);
        var redes = await _clientes.ConsultarSomenteLeitura()
            .Where(c => c.PlanoId != null)
            .GroupBy(c => c.PlanoId)
            .Select(g => new { PlanoId = g.Key, Quantidade = g.Count() })
            .ToListAsync(cancelamento);
        var lista = new List<PlanoDto>();
        foreach (Plano plano in planos)
        {
            PlanoDto dto = ParaDto(plano);
            var uso = redes.FirstOrDefault(r => r.PlanoId == plano.Id);
            if (uso != null)
            {
                dto.Redes = uso.Quantidade;
            }
            lista.Add(dto);
        }
        return lista;
    }

    public async Task<Resultado<PlanoDto>> CriarAsync(DadosPlanoDto dados, CancellationToken cancelamento)
    {
        Resultado validacao = Validar(dados);
        if (!validacao.Sucesso)
        {
            return Resultado<PlanoDto>.Invalido(validacao.Mensagem!);
        }
        string nome = dados.Nome.Trim();
        bool emUso = await _planos.ExisteAsync(p => p.Nome == nome, cancelamento);
        if (emUso)
        {
            return Resultado<PlanoDto>.Conflito(MensagemNomeEmUso);
        }
        var plano = new Plano();
        Aplicar(plano, dados);
        _planos.Adicionar(plano);
        await _planos.SalvarAsync(cancelamento);
        return Resultado<PlanoDto>.Ok(ParaDto(plano));
    }

    /// <summary>
    /// Muda nome, preço, limites e ativo. Baixar um limite não bloqueia o que já existe: só os novos
    /// cadastros. O preço novo vale para as próximas assinaturas (as do gateway seguem com o valor delas).
    /// </summary>
    public async Task<Resultado<PlanoDto>> AlterarAsync(int planoId, DadosPlanoDto dados, CancellationToken cancelamento)
    {
        Resultado validacao = Validar(dados);
        if (!validacao.Sucesso)
        {
            return Resultado<PlanoDto>.Invalido(validacao.Mensagem!);
        }
        Plano? plano = await _planos.Consultar().FirstOrDefaultAsync(p => p.Id == planoId, cancelamento);
        if (plano == null)
        {
            return Resultado<PlanoDto>.NaoEncontrado(MensagemNaoEncontrado);
        }
        string nome = dados.Nome.Trim();
        bool emUso = await _planos.ExisteAsync(p => p.Nome == nome && p.Id != planoId, cancelamento);
        if (emUso)
        {
            return Resultado<PlanoDto>.Conflito(MensagemNomeEmUso);
        }
        Aplicar(plano, dados);
        await _planos.SalvarAsync(cancelamento);
        return Resultado<PlanoDto>.Ok(ParaDto(plano));
    }

    public static PlanoDto ParaDto(Plano plano)
    {
        var dto = new PlanoDto();
        dto.Id = plano.Id;
        dto.Nome = plano.Nome;
        dto.PrecoMensal = plano.PrecoMensal;
        dto.LimiteCnpjs = plano.LimiteCnpjs;
        dto.LimiteUsuarios = plano.LimiteUsuarios;
        dto.LimiteClientesFinais = plano.LimiteClientesFinais;
        dto.LimiteAcessosClientesFinais = plano.LimiteAcessosClientesFinais;
        dto.Ativo = plano.Ativo;
        return dto;
    }

    private static void Aplicar(Plano plano, DadosPlanoDto dados)
    {
        plano.Nome = dados.Nome.Trim();
        plano.PrecoMensal = dados.PrecoMensal;
        plano.LimiteCnpjs = dados.LimiteCnpjs;
        plano.LimiteUsuarios = dados.LimiteUsuarios;
        plano.LimiteClientesFinais = dados.LimiteClientesFinais;
        plano.LimiteAcessosClientesFinais = dados.LimiteAcessosClientesFinais;
        plano.Ativo = dados.Ativo;
    }

    private static Resultado Validar(DadosPlanoDto dados)
    {
        string nome = (dados.Nome ?? "").Trim();
        if (nome == "" || nome.Length > 100)
        {
            return Resultado.Invalido("Informe o nome do plano (até 100 caracteres).");
        }
        if (dados.PrecoMensal < 0)
        {
            return Resultado.Invalido("O preço mensal não pode ser negativo.");
        }
        if (LimiteInvalido(dados.LimiteCnpjs) || LimiteInvalido(dados.LimiteUsuarios) || LimiteInvalido(dados.LimiteClientesFinais)
            || LimiteInvalido(dados.LimiteAcessosClientesFinais))
        {
            return Resultado.Invalido("Os limites vão de 1 a 10.000, ou vazios para sem limite.");
        }
        return Resultado.Ok();
    }

    private static bool LimiteInvalido(int? limite)
    {
        return limite.HasValue && (limite.Value < 1 || limite.Value > 10000);
    }
}
