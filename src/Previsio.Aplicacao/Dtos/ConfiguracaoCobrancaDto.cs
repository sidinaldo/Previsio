namespace Previsio.Aplicacao.Dtos;

/// <summary>Prazos da cobrança, iguais para todas as redes (seção Cobranca).</summary>
public class ConfiguracaoCobrancaDto : ConfiguracaoSecaoDto
{
    // Dias com fatura vencida antes de a rede sair dos jobs (1 a 60)
    public int DiasToleranciaInadimplencia { get; set; }
    // Dias de leitura garantida depois do bloqueio (1 a 365)
    public int DiasSomenteLeitura { get; set; }
}
