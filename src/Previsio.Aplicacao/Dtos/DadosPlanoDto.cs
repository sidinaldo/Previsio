namespace Previsio.Aplicacao.Dtos;

/// <summary>Cadastro e alteração de plano (só o admin). Limite vazio = sem limite.</summary>
public class DadosPlanoDto
{
    public string Nome { get; set; } = "";
    public decimal PrecoMensal { get; set; }
    public int? LimiteCnpjs { get; set; }
    public int? LimiteUsuarios { get; set; }
    public int? LimiteClientesFinais { get; set; }
    public bool Ativo { get; set; } = true;
}
