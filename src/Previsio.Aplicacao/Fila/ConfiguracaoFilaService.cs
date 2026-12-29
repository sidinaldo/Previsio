using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Fila;

/// <summary>O que entra na fila do dia do BPO e se ela é a tela inicial da equipe.</summary>
public class ConfiguracaoFilaService
{
    public const int MaximoDiasContas = 15;
    public const int MaximoDiasCertificado = 90;
    public const string MensagemTipos = "Escolha pelo menos um tipo de pendência para a fila.";
    public const string MensagemDiasContas = "Os próximos vencimentos vão de 1 a 15 dias.";
    public const string MensagemDiasCertificado = "O aviso do certificado vai de 1 a 90 dias.";

    private readonly IRepositorio<Cliente> _clientes;

    public ConfiguracaoFilaService(IRepositorio<Cliente> clientes)
    {
        _clientes = clientes;
    }

    public async Task<Resultado<ConfiguracaoFilaDto>> ObterAsync(int clienteId, CancellationToken cancelamento)
    {
        Cliente? bpo = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        return Validar(bpo) ?? Resultado<ConfiguracaoFilaDto>.Ok(ParaDto(bpo!));
    }

    public async Task<Resultado<ConfiguracaoFilaDto>> AlterarAsync(int clienteId, ConfiguracaoFilaDto dados, CancellationToken cancelamento)
    {
        Cliente? bpo = await _clientes.Consultar().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        Resultado<ConfiguracaoFilaDto>? recusa = Validar(bpo);
        if (recusa != null)
        {
            return recusa;
        }

        var ligados = new List<TipoItemFila>();
        foreach (string nome in dados.Tipos ?? new List<string>())
        {
            TipoItemFila tipo;
            if (!Enum.TryParse(nome, out tipo) || !Enum.IsDefined(tipo))
            {
                return Resultado<ConfiguracaoFilaDto>.Invalido("Tipo de pendência desconhecido: " + nome + ".");
            }
            ligados.Add(tipo);
        }
        if (ligados.Count == 0)
        {
            return Resultado<ConfiguracaoFilaDto>.Invalido(MensagemTipos);
        }
        if (dados.DiasContas < 1 || dados.DiasContas > MaximoDiasContas)
        {
            return Resultado<ConfiguracaoFilaDto>.Invalido(MensagemDiasContas);
        }
        if (dados.DiasCertificado < 1 || dados.DiasCertificado > MaximoDiasCertificado)
        {
            return Resultado<ConfiguracaoFilaDto>.Invalido(MensagemDiasCertificado);
        }

        // Guarda os desligados: um tipo novo do Previsio já nasce ligado
        List<string> desligados = Enum.GetValues<TipoItemFila>().Where(t => !ligados.Contains(t)).Select(t => t.ToString()).ToList();
        bpo!.FilaTiposDesligados = null;
        if (desligados.Count > 0)
        {
            bpo.FilaTiposDesligados = string.Join(",", desligados);
        }
        bpo.FilaDiasContas = dados.DiasContas;
        bpo.FilaDiasCertificado = dados.DiasCertificado;
        bpo.FilaTelaInicial = dados.TelaInicial;
        await _clientes.SalvarAsync(cancelamento);
        return Resultado<ConfiguracaoFilaDto>.Ok(ParaDto(bpo));
    }

    public static bool Ligado(Cliente bpo, TipoItemFila tipo)
    {
        return !(bpo.FilaTiposDesligados ?? "").Split(',').Contains(tipo.ToString());
    }

    private static Resultado<ConfiguracaoFilaDto>? Validar(Cliente? bpo)
    {
        if (bpo == null)
        {
            return Resultado<ConfiguracaoFilaDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        if (!bpo.EhBpo)
        {
            return Resultado<ConfiguracaoFilaDto>.Invalido(ClientesFinaisService.MensagemNaoBpo);
        }
        return null;
    }

    private static ConfiguracaoFilaDto ParaDto(Cliente bpo)
    {
        var dto = new ConfiguracaoFilaDto();
        dto.Tipos = Enum.GetValues<TipoItemFila>().Where(t => Ligado(bpo, t)).Select(t => t.ToString()).ToList();
        dto.DiasContas = bpo.FilaDiasContas;
        dto.DiasCertificado = bpo.FilaDiasCertificado;
        dto.TelaInicial = bpo.FilaTelaInicial;
        return dto;
    }
}
