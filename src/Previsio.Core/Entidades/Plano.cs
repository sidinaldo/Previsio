namespace Previsio.Core.Entidades;

/// <summary>
/// Plano de assinatura do Previsio: preço mensal e limites. Limite nulo = sem limite.
/// Cadastrado pelo admin da Soft.IO; a rede sem plano fica no teste grátis (sem limites).
/// </summary>
public class Plano
{
    public int Id { get; set; }
    public string Nome { get; set; } = "";
    public decimal PrecoMensal { get; set; }
    // Empresas (CNPJs) ativas
    public int? LimiteCnpjs { get; set; }
    // Usuários ativos da própria rede (sem contar o admin da Soft.IO nem os acessos de clientes finais do BPO)
    public int? LimiteUsuarios { get; set; }
    // Clientes finais ativos (só faz diferença na rede BPO)
    public int? LimiteClientesFinais { get; set; }

    // Usuários ativos de clientes finais, contados à parte da equipe (só faz diferença na rede BPO)
    public int? LimiteAcessosClientesFinais { get; set; }
    // Plano desativado não pode ser escolhido para novas redes; quem já tem continua
    public bool Ativo { get; set; } = true;
    public DateTime CriadoEm { get; set; } = DateTime.UtcNow;
}
