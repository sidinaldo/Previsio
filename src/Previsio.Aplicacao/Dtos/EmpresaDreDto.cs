namespace Previsio.Aplicacao.Dtos;

/// <summary>O DRE de uma empresa (CNPJ) da rede.</summary>
public class EmpresaDreDto
{
    public int EmpresaId { get; set; }
    public string Nome { get; set; } = "";
    public string Cnpj { get; set; } = "";
    public BlocoDreDto Dre { get; set; } = new BlocoDreDto();
}
