using Microsoft.AspNetCore.DataProtection;
using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Aplicacao.Cobranca;

/// <summary>
/// Limites do plano: CNPJs, usuários e clientes finais recusados com 409 (Conflito) e mensagem clara
/// quando o plano já está no limite; o que existe acima do limite continua; sem plano, sem limite.
/// </summary>
public class LimitesPlanoTests
{
    private static readonly string[] CnpjsValidos =
    {
        "11222333000181", "11444777000161", "45987123000104", "19131243000197", "11222333000262"
    };

    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());

    private Plano Plano(string nome, int? cnpjs, int? usuarios = null, int? finais = null)
    {
        var plano = new Plano();
        plano.Nome = nome;
        plano.PrecoMensal = 99;
        plano.LimiteCnpjs = cnpjs;
        plano.LimiteUsuarios = usuarios;
        plano.LimiteClientesFinais = finais;
        plano.Ativo = true;
        _db.Planos.Add(plano);
        _db.SaveChanges();
        return plano;
    }

    private Cliente Rede(Plano? plano, bool bpo = false)
    {
        var rede = new Cliente();
        rede.Nome = "Rede " + Guid.NewGuid().ToString("N").Substring(0, 6);
        rede.PlanoId = plano?.Id;
        rede.EhBpo = bpo;
        _db.Clientes.Add(rede);
        _db.SaveChanges();
        return rede;
    }

    private void Empresa(Cliente rede, string cnpj, bool ativa = true)
    {
        var empresa = new Empresa();
        empresa.ClienteId = rede.Id;
        empresa.Nome = "Loja " + cnpj.Substring(10);
        empresa.Cnpj = cnpj;
        empresa.Ativo = ativa;
        _db.Empresas.Add(empresa);
        _db.SaveChanges();
    }

    private static NovaEmpresaDto Nova(string cnpj)
    {
        var dados = new NovaEmpresaDto();
        dados.Nome = "Nova";
        dados.Cnpj = cnpj;
        return dados;
    }

    [Fact]
    public async Task Plano_de_3_CNPJs_com_3_ativos_recusa_o_quarto_com_409_e_mensagem_clara()
    {
        Cliente rede = Rede(Plano("Até 3 CNPJs", 3));
        Empresa(rede, CnpjsValidos[0]);
        Empresa(rede, CnpjsValidos[1]);
        Empresa(rede, CnpjsValidos[2]);

        Resultado<EmpresaDto> quarto = await ServicosDeTeste.Empresas(_db, _protetor).CriarAsync(rede.Id, Nova(CnpjsValidos[3]), CancellationToken.None);

        Assert.Equal(TipoResultado.Conflito, quarto.Tipo);
        Assert.StartsWith("Seu plano permite até 3 CNPJs.", quarto.Mensagem);
        Assert.Equal(3, _db.Empresas.Count(e => e.ClienteId == rede.Id));
    }

    [Fact]
    public async Task Empresa_inativa_nao_conta_e_o_terceiro_entra()
    {
        Cliente rede = Rede(Plano("Até 3 CNPJs", 3));
        Empresa(rede, CnpjsValidos[0]);
        Empresa(rede, CnpjsValidos[1]);
        Empresa(rede, CnpjsValidos[2], ativa: false);

        Resultado<EmpresaDto> terceiro = await ServicosDeTeste.Empresas(_db, _protetor).CriarAsync(rede.Id, Nova(CnpjsValidos[3]), CancellationToken.None);

        Assert.True(terceiro.Sucesso);
    }

    [Fact]
    public async Task Reativar_empresa_alem_do_limite_tambem_e_recusado()
    {
        Cliente rede = Rede(Plano("Até 1 CNPJ", 1));
        Empresa(rede, CnpjsValidos[0]);
        Empresa(rede, CnpjsValidos[1], ativa: false);
        int inativa = _db.Empresas.Single(e => !e.Ativo).Id;

        var dados = new AlteracaoEmpresaDto();
        dados.Ativo = true;
        Resultado<EmpresaDto> reativada = await ServicosDeTeste.Empresas(_db, _protetor)
            .AlterarAsync(inativa, dados, UsuarioDeTeste.PrincipalAdmin(), CancellationToken.None);

        Assert.Equal(TipoResultado.Conflito, reativada.Tipo);
        Assert.StartsWith("Seu plano permite até 1 CNPJ.", reativada.Mensagem);
    }

    [Fact]
    public async Task Sem_plano_nao_tem_limite()
    {
        Cliente rede = Rede(null);
        for (int i = 0; i < 4; i++)
        {
            Empresa(rede, CnpjsValidos[i]);
        }

        Resultado<EmpresaDto> quinta = await ServicosDeTeste.Empresas(_db, _protetor).CriarAsync(rede.Id, Nova(CnpjsValidos[4]), CancellationToken.None);

        Assert.True(quinta.Sucesso);
    }

    [Fact]
    public async Task Plano_sem_limite_de_CNPJs_aceita_qualquer_quantidade()
    {
        Cliente rede = Rede(Plano("CNPJs sem limite", null));
        for (int i = 0; i < 4; i++)
        {
            Empresa(rede, CnpjsValidos[i]);
        }

        Resultado<EmpresaDto> quinta = await ServicosDeTeste.Empresas(_db, _protetor).CriarAsync(rede.Id, Nova(CnpjsValidos[4]), CancellationToken.None);

        Assert.True(quinta.Sucesso);
    }

    [Fact]
    public async Task Rede_ja_acima_do_limite_continua_com_as_empresas_e_ve_o_aviso()
    {
        Plano plano = Plano("Até 3 CNPJs", 3);
        Cliente rede = Rede(plano);
        for (int i = 0; i < 4; i++)
        {
            Empresa(rede, CnpjsValidos[i]);
        }

        Resultado<ClienteDto> obtido = await ServicosDeTeste.ClientesComCobranca(_db, _protetor).ObterAsync(rede.Id, CancellationToken.None);

        Assert.Equal(4, _db.Empresas.Count(e => e.ClienteId == rede.Id && e.Ativo));
        Assert.Equal("Até 3 CNPJs", obtido.Valor!.PlanoNome);
        Assert.NotNull(obtido.Valor.AvisoLimite);
        Assert.Contains("4 CNPJs para até 3", obtido.Valor.AvisoLimite);
        Assert.Contains("continua funcionando", obtido.Valor.AvisoLimite);
    }

    [Fact]
    public async Task Rede_dentro_do_limite_nao_tem_aviso()
    {
        Cliente rede = Rede(Plano("Até 3 CNPJs", 3));
        Empresa(rede, CnpjsValidos[0]);

        Resultado<ClienteDto> obtido = await ServicosDeTeste.ClientesComCobranca(_db, _protetor).ObterAsync(rede.Id, CancellationToken.None);

        Assert.Null(obtido.Valor!.AvisoLimite);
    }

    [Fact]
    public async Task Limite_de_usuarios_recusa_o_novo_usuario_da_rede()
    {
        Cliente rede = Rede(Plano("Até 3 CNPJs", 3, usuarios: 1));
        var existente = new Usuario();
        existente.Nome = "Dono";
        existente.Email = "dono@rede.com";
        existente.SenhaHash = "x";
        existente.Perfil = PerfilUsuario.Gestor;
        existente.ClienteId = rede.Id;
        existente.Ativo = true;
        _db.Usuarios.Add(existente);
        _db.SaveChanges();

        var dados = new NovoUsuarioDto();
        dados.Nome = "Financeiro";
        dados.Email = "financeiro@rede.com";
        dados.Senha = "senha-boa-123";
        dados.Perfil = "Cliente";
        dados.ClienteId = rede.Id;
        Resultado<UsuarioDto> novo = await ServicosDeTeste.Usuarios(_db).CriarAsync(UsuarioDeTeste.PrincipalAdmin(), dados, CancellationToken.None);

        Assert.Equal(TipoResultado.Conflito, novo.Tipo);
        Assert.StartsWith("Seu plano permite até 1 usuário.", novo.Mensagem);
    }

    [Fact]
    public async Task Limite_de_clientes_finais_recusa_o_novo_cliente_final()
    {
        Cliente rede = Rede(Plano("BPO pequeno", null, finais: 1), bpo: true);
        var primeiro = new NovoClienteFinalDto();
        primeiro.Nome = "Auto Peças Alfa";
        var segundo = new NovoClienteFinalDto();
        segundo.Nome = "Mercado Beta";

        Resultado<ClienteFinalDto> ok = await ServicosDeTeste.ClientesFinais(_db).CriarAsync(rede.Id, primeiro, CancellationToken.None);
        Resultado<ClienteFinalDto> recusado = await ServicosDeTeste.ClientesFinais(_db).CriarAsync(rede.Id, segundo, CancellationToken.None);

        Assert.True(ok.Sucesso);
        Assert.Equal(TipoResultado.Conflito, recusado.Tipo);
        Assert.StartsWith("Seu plano permite até 1 cliente final.", recusado.Mensagem);
    }
}
