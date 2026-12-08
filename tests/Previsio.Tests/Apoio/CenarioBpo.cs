using Previsio.Core.Entidades;
using Previsio.Data;

namespace Previsio.Tests.Apoio;

/// <summary>
/// Um BPO com dois clientes finais (Alfa e Beta), cada um com 2 CNPJs, mais uma empresa do BPO
/// sem cliente final, e uma rede comum com 2 lojas. Os valores e fornecedores de cada cliente final
/// são inconfundíveis, para conferir que nada de um aparece no outro.
/// </summary>
public class CenarioBpo
{
    // Valores de Alfa, de Beta, do BPO (sem cliente final) e da rede comum
    public const decimal ValorA1 = 101.11m;
    public const decimal ValorA2 = 202.22m;
    public const decimal ValorB1 = 9091.01m;
    public const decimal ValorB2 = 9092.02m;
    public const decimal ValorSemVinculo = 555.55m;
    public const decimal ValorRedeComum = 333.33m;
    public const decimal VencidaB = 8080.08m;
    public const string FornecedorAlfa = "FORNECEDOR ALFA";
    public const string FornecedorBeta = "FORNECEDOR BETA";

    public Cliente Bpo { get; private set; } = null!;
    public ClienteFinal Alfa { get; private set; } = null!;
    public ClienteFinal Beta { get; private set; } = null!;
    public Empresa A1 { get; private set; } = null!;
    public Empresa A2 { get; private set; } = null!;
    public Empresa B1 { get; private set; } = null!;
    public Empresa B2 { get; private set; } = null!;
    public Empresa SemVinculo { get; private set; } = null!;
    public Cliente RedeComum { get; private set; } = null!;
    public Empresa Loja1 { get; private set; } = null!;
    public Empresa Loja2 { get; private set; } = null!;
    public Usuario GestorBpo { get; private set; } = null!;
    public Usuario UsuarioBpo { get; private set; } = null!;
    public Usuario UsuarioAlfa { get; private set; } = null!;
    public Usuario UsuarioBeta { get; private set; } = null!;
    public Usuario UsuarioRedeComum { get; private set; } = null!;

    private int _erpId = 1;
    private readonly PrevisioDbContext _db;

    private CenarioBpo(PrevisioDbContext db)
    {
        _db = db;
    }

    /// <summary>"hoje": o dia de Brasília que o serviço testado considera.</summary>
    public static async Task<CenarioBpo> CriarAsync(PrevisioDbContext db, DateTime hoje)
    {
        var cenario = new CenarioBpo(db);
        await cenario.MontarAsync(hoje.Date);
        return cenario;
    }

    private async Task MontarAsync(DateTime hoje)
    {
        Bpo = new Cliente { Nome = "BPO Contábil", EhBpo = true };
        RedeComum = new Cliente { Nome = "Rede Comum" };
        _db.Clientes.Add(Bpo);
        _db.Clientes.Add(RedeComum);
        await _db.SaveChangesAsync();

        Alfa = new ClienteFinal { ClienteId = Bpo.Id, Nome = "Auto Peças Alfa", DestinoAlertas = DestinoAlertasBpo.Bpo };
        Beta = new ClienteFinal { ClienteId = Bpo.Id, Nome = "Mercado Beta", DestinoAlertas = DestinoAlertasBpo.Bpo };
        _db.ClientesFinais.Add(Alfa);
        _db.ClientesFinais.Add(Beta);
        await _db.SaveChangesAsync();

        A1 = Empresa(Bpo, Alfa, "Alfa Matriz", "11111111000101");
        A2 = Empresa(Bpo, Alfa, "Alfa Filial", "11111111000202");
        B1 = Empresa(Bpo, Beta, "Beta Centro", "22222222000101");
        B2 = Empresa(Bpo, Beta, "Beta Bairro", "22222222000202");
        SemVinculo = Empresa(Bpo, null, "Escritório BPO", "33333333000101");
        Loja1 = Empresa(RedeComum, null, "Loja 1", "44444444000101");
        Loja2 = Empresa(RedeComum, null, "Loja 2", "44444444000202");
        await _db.SaveChangesAsync();

        Conta(A1, hoje.AddDays(3), ValorA1, FornecedorAlfa);
        Conta(A2, hoje.AddDays(3), ValorA2, FornecedorAlfa);
        Conta(B1, hoje.AddDays(3), ValorB1, FornecedorBeta);
        Conta(B2, hoje.AddDays(3), ValorB2, FornecedorBeta);
        Conta(B1, hoje.AddDays(-5), VencidaB, FornecedorBeta);
        Conta(SemVinculo, hoje.AddDays(3), ValorSemVinculo, "FORNECEDOR BPO");
        Conta(Loja1, hoje.AddDays(3), ValorRedeComum, "FORNECEDOR REDE");
        Conta(Loja2, hoje.AddDays(3), ValorRedeComum, "FORNECEDOR REDE");
        Receber(B1, hoje.AddDays(4), 7777.77m);
        Receber(A1, hoje.AddDays(4), 11.11m);

        Nota(Bpo, A1, "1001", FornecedorAlfa, 101.11m, StatusNota.SemParcelas);
        Nota(Bpo, B1, "2001", FornecedorBeta, 9999.99m, StatusNota.SemParcelas);
        Nota(Bpo, B2, "2002", FornecedorBeta, 8888.88m, StatusNota.Lancada);

        GestorBpo = Usuario("Gestora BPO", "gestora@bpo.com", Bpo, null, PerfilUsuario.Gestor);
        UsuarioBpo = Usuario("Analista BPO", "analista@bpo.com", Bpo, null, PerfilUsuario.Cliente);
        UsuarioAlfa = Usuario("Ana Alfa", "ana@alfa.com", Bpo, Alfa, PerfilUsuario.Cliente);
        UsuarioBeta = Usuario("Bruno Beta", "bruno@beta.com", Bpo, Beta, PerfilUsuario.Cliente);
        UsuarioRedeComum = Usuario("Carla Rede", "carla@rede.com", RedeComum, null, PerfilUsuario.Cliente);
        await _db.SaveChangesAsync();
    }

    private Empresa Empresa(Cliente rede, ClienteFinal? clienteFinal, string nome, string cnpj)
    {
        var empresa = new Empresa { ClienteId = rede.Id, Nome = nome, Cnpj = cnpj, ErpRefreshTokenProtegido = "x" };
        if (clienteFinal != null)
        {
            empresa.ClienteFinalId = clienteFinal.Id;
        }
        _db.Empresas.Add(empresa);
        return empresa;
    }

    private void Conta(Empresa empresa, DateTime vencimento, decimal valor, string fornecedor)
    {
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = empresa.Id, ErpId = _erpId++, Vencimento = vencimento, Valor = valor,
            Situacao = SituacaoConta.EmAberto, FornecedorNome = fornecedor
        });
    }

    private void Receber(Empresa empresa, DateTime vencimento, decimal valor)
    {
        _db.ContasReceber.Add(new ContaReceberSincronizada
        {
            EmpresaId = empresa.Id, ErpId = _erpId++, Vencimento = vencimento, Valor = valor,
            Situacao = SituacaoConta.EmAberto, ClienteNome = "Cliente de " + empresa.Nome
        });
    }

    private void Nota(Cliente rede, Empresa empresa, string numero, string fornecedor, decimal valor, StatusNota status)
    {
        _db.NotasFiscais.Add(new NotaFiscal
        {
            ClienteId = rede.Id, EmpresaId = empresa.Id, Numero = numero, ChaveAcesso = "CHAVE" + numero,
            NomeFornecedor = fornecedor, ValorTotal = valor, Status = status, CnpjDestinatario = empresa.Cnpj,
            RecebidaEm = DateTime.UtcNow.AddHours(-1), MensagemErro = "Sem vencimentos no XML"
        });
    }

    private Usuario Usuario(string nome, string email, Cliente rede, ClienteFinal? clienteFinal, PerfilUsuario perfil)
    {
        var usuario = new Usuario { Nome = nome, Email = email, SenhaHash = "x", ClienteId = rede.Id, Perfil = perfil };
        if (clienteFinal != null)
        {
            usuario.ClienteFinalId = clienteFinal.Id;
        }
        _db.Usuarios.Add(usuario);
        return usuario;
    }
}
