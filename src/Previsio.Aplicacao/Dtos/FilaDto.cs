namespace Previsio.Aplicacao.Dtos;

public class FilaDto
{
    public List<ItemFilaDto> Itens { get; set; } = new List<ItemFilaDto>();
    public List<ItemFilaDto> Adiados { get; set; } = new List<ItemFilaDto>();
}

public class ItemFilaDto
{
    public string Tipo { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Detalhe { get; set; } = "";
    // Tela que resolve, com os filtros
    public string Link { get; set; } = "";
    public int? EmpresaId { get; set; }
    public int? ClienteFinalId { get; set; }
    public string? ClienteFinalNome { get; set; }
    public int Quantidade { get; set; } = 1;
    public decimal? Valor { get; set; }
    // O que identifica a pendência ao adiar; um grupo de contas tem uma chave por conta
    public List<string> Chaves { get; set; } = new List<string>();
    // Só nos adiados
    public DateTime? AdiadoAte { get; set; }
    public string? Motivo { get; set; }
    public string? AdiadoPor { get; set; }
}

public class AdiarFilaDto
{
    public List<string>? Chaves { get; set; }
    public DateTime? Ate { get; set; }
    public string? Motivo { get; set; }
}

public class RetomarFilaDto
{
    public List<string>? Chaves { get; set; }
}

public class ConfiguracaoFilaDto
{
    // Tipos de pendência que entram na fila (nomes de TipoItemFila)
    public List<string>? Tipos { get; set; }
    public int DiasContas { get; set; }
    public int DiasCertificado { get; set; }
    public bool TelaInicial { get; set; }
}
