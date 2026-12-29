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

    private ClienteFinal Final(Cliente rede)
    {
        var final = new ClienteFinal();
        final.ClienteId = rede.Id;
        final.Nome = "Auto Peças Alfa";
        _db.ClientesFinais.Add(final);
        _db.SaveChanges();
        return final;
    }

    private Usuario Existente(Cliente rede, string email, ClienteFinal? final = null, bool ativo = true)
    {
        var usuario = new Usuario();
        usuario.Nome = email;
        usuario.Email = email;
        usuario.SenhaHash = "x";
        usuario.Perfil = PerfilUsuario.Cliente;
        usuario.ClienteId = rede.Id;
        usuario.ClienteFinalId = final?.Id;
        usuario.Ativo = ativo;
        _db.Usuarios.Add(usuario);
        _db.SaveChanges();
        return usuario;
    }

    private Task<Resultado<UsuarioDto>> CriarUsuario(Cliente rede, string email, ClienteFinal? final = null)
    {
        var dados = new NovoUsuarioDto();
        dados.Nome = "Novo";
        dados.Email = email;
        dados.Senha = "senha-boa-123";
        dados.Perfil = "Cliente";
        dados.ClienteId = rede.Id;
        dados.ClienteFinalId = final?.Id;
        return ServicosDeTeste.Usuarios(_db).CriarAsync(UsuarioDeTeste.PrincipalAdmin(), dados, CancellationToken.None);
    }

    private Task<Resultado<UsuarioDto>> AlterarUsuario(Usuario usuario, AlteracaoUsuarioDto dados)
    {
        return ServicosDeTeste.Usuarios(_db).AlterarAsync(UsuarioDeTeste.PrincipalAdmin(), usuario.Id, dados, CancellationToken.None);
    }

    private Plano PlanoComAcessos(int? usuarios, int? acessos)
    {
        Plano plano = Plano("BPO de teste", null, usuarios: usuarios);
        plano.LimiteAcessosClientesFinais = acessos;
        _db.SaveChanges();
        return plano;
    }

    [Fact]
    public async Task Acessos_de_clientes_finais_nao_ocupam_as_vagas_da_equipe_do_BPO()
    {
        Cliente rede = Rede(PlanoComAcessos(1, null), bpo: true);
        ClienteFinal final = Final(rede);
        Existente(rede, "final1@alfa.com", final);
        Existente(rede, "final2@alfa.com", final);

        Resultado<UsuarioDto> equipe = await CriarUsuario(rede, "equipe1@bpo.com");
        Resultado<UsuarioDto> acesso = await CriarUsuario(rede, "final3@alfa.com", final);
        Resultado<UsuarioDto> segundo = await CriarUsuario(rede, "equipe2@bpo.com");

        Assert.True(equipe.Sucesso);
        Assert.True(acesso.Sucesso);
        Assert.Equal(TipoResultado.Conflito, segundo.Tipo);
        Assert.StartsWith("Seu plano permite até 1 usuário.", segundo.Mensagem);
    }

    [Fact]
    public async Task Limite_de_acessos_recusa_so_o_usuario_de_cliente_final()
    {
        Cliente rede = Rede(PlanoComAcessos(null, 1), bpo: true);
        ClienteFinal final = Final(rede);
        Existente(rede, "final1@alfa.com", final);

        Resultado<UsuarioDto> acesso = await CriarUsuario(rede, "final2@alfa.com", final);
        Resultado<UsuarioDto> equipe = await CriarUsuario(rede, "equipe@bpo.com");

        Assert.Equal(TipoResultado.Conflito, acesso.Tipo);
        Assert.StartsWith("Seu plano permite até 1 acesso de cliente final.", acesso.Mensagem);
        Assert.True(equipe.Sucesso);
    }

    [Fact]
    public async Task Trocar_entre_equipe_e_cliente_final_confere_o_limite_do_destino()
    {
        Cliente rede = Rede(PlanoComAcessos(1, 1), bpo: true);
        ClienteFinal final = Final(rede);
        // O primeiro id é o do admin de teste, que não pode mudar o próprio cliente final
        Existente(rede, "inativo@bpo.com", ativo: false);
        Usuario equipe = Existente(rede, "equipe@bpo.com");
        Usuario acesso = Existente(rede, "final@alfa.com", final);

        Resultado<UsuarioDto> paraEquipe = await AlterarUsuario(acesso, new AlteracaoUsuarioDto { ClienteFinalId = 0 });
        Resultado<UsuarioDto> paraFinal = await AlterarUsuario(equipe, new AlteracaoUsuarioDto { ClienteFinalId = final.Id });
        Resultado<UsuarioDto> soNome = await AlterarUsuario(acesso, new AlteracaoUsuarioDto { Nome = "Outro nome" });

        Assert.StartsWith("Seu plano permite até 1 usuário.", paraEquipe.Mensagem);
        Assert.StartsWith("Seu plano permite até 1 acesso de cliente final.", paraFinal.Mensagem);
        Assert.True(soNome.Sucesso);
        _db.ChangeTracker.Clear();
        Assert.Equal(final.Id, _db.Usuarios.Single(u => u.Id == acesso.Id).ClienteFinalId);
        Assert.Null(_db.Usuarios.Single(u => u.Id == equipe.Id).ClienteFinalId);
    }

    [Fact]
    public async Task Reativar_confere_o_limite_do_tipo_do_usuario()
    {
        Cliente rede = Rede(PlanoComAcessos(1, 1), bpo: true);
        ClienteFinal final = Final(rede);
        Existente(rede, "final1@alfa.com", final);
        Usuario acessoInativo = Existente(rede, "final2@alfa.com", final, ativo: false);
        Usuario equipeInativa = Existente(rede, "equipe@bpo.com", ativo: false);

        Resultado<UsuarioDto> acesso = await AlterarUsuario(acessoInativo, new AlteracaoUsuarioDto { Ativo = true });
        Resultado<UsuarioDto> equipe = await AlterarUsuario(equipeInativa, new AlteracaoUsuarioDto { Ativo = true });

        Assert.Equal(TipoResultado.Conflito, acesso.Tipo);
        Assert.True(equipe.Sucesso);
    }

    [Fact]
    public async Task Aviso_da_rede_separa_equipe_e_acessos()
    {
        Cliente rede = Rede(PlanoComAcessos(1, 1), bpo: true);
        ClienteFinal final = Final(rede);
        Existente(rede, "equipe@bpo.com");
        Existente(rede, "final1@alfa.com", final);
        Existente(rede, "final2@alfa.com", final);

        Resultado<ClienteDto> obtido = await ServicosDeTeste.ClientesComCobranca(_db, _protetor).ObterAsync(rede.Id, CancellationToken.None);

        Assert.Contains("(2 acessos de clientes finais para até 1)", obtido.Valor!.AvisoLimite);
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
