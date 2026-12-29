namespace Previsio.Aplicacao.Dtos;

public class UsuarioDto
{
    public int Id { get; set; }
    public int? ClienteId { get; set; }
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string Perfil { get; set; } = "";
    public bool Ativo { get; set; }
    public DateTime? UltimoAcessoEm { get; set; }
    // Admin e Gestor informam o saldo inicial das empresas; o Cliente só vê
    public bool PodeAlterarSaldoInicial { get; set; }
    // Só no login e em /auth/eu: nome do ERP da rede do usuário nos textos do painel; nulo para o admin
    public string? ErpNome { get; set; }
    // Usuário de um cliente final de BPO: só consulta as empresas desse cliente final
    public int? ClienteFinalId { get; set; }
    public string? ClienteFinalNome { get; set; }
    // Equipe do BPO: só vê os clientes finais da carteira (ids em Carteira, que só vem no cadastro de usuários)
    public bool SoCarteira { get; set; }
    public List<int> Carteira { get; set; } = new List<int>();
    // Só no login e em /auth/eu: a rede do usuário está no modo BPO (mostra o filtro por cliente final)
    public bool RedeBpo { get; set; }
    // Idem: a equipe do BPO entra direto na fila do dia
    public bool FilaTelaInicial { get; set; }
    // Só consulta (painel, dossiê, contas, notas): o menu não mostra cadastro nem configuração
    public bool SomenteConsulta { get; set; }
}
