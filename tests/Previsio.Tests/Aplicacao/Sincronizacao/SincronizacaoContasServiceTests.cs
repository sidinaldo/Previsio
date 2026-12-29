using Previsio.Aplicacao.Abstracoes.Erp;
using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Tests.Apoio;
using Previsio.Aplicacao.Bling;
using Previsio.Aplicacao.Sincronizacao;
using Previsio.Bling;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Core.Pagamento;
using Previsio.Data;
using Previsio.Infra.Seguranca;
using Xunit;

namespace Previsio.Tests.Aplicacao.Sincronizacao;

public class SincronizacaoContasServiceTests
{
    private readonly PrevisioDbContext _db = BancoEmMemoria.Criar();
    private readonly ProtetorSegredos _protetor = new ProtetorSegredos(new EphemeralDataProtectionProvider());
    private readonly DateTime _hoje = RelogioBrasil.Hoje();

    private SincronizacaoContasService CriarServico(RespostasFixas respostas)
    {
        IErp bling = BlingDeTeste.Criar(respostas);
        var tokens = ServicosDeTeste.TokenBlingService(bling, _db, _protetor, NullLogger<TokenBlingService>.Instance);
        return ServicosDeTeste.SincronizacaoContasService(_db, bling, tokens, Options.Create(new SincronizacaoOptions()));
    }

    private async Task<Empresa> CadastrarEmpresa(Cliente rede, string cnpj, bool conectada)
    {
        var empresa = new Empresa { ClienteId = rede.Id, Nome = "Loja " + cnpj, Cnpj = cnpj };
        if (conectada)
        {
            empresa.ErpAccessTokenProtegido = _protetor.Proteger("access-valido");
            empresa.ErpRefreshTokenProtegido = _protetor.Proteger("refresh-valido");
            empresa.ErpTokenExpiraEm = DateTime.UtcNow.AddHours(2);
        }
        _db.Empresas.Add(empresa);
        await _db.SaveChangesAsync();
        return empresa;
    }

    private async Task<Cliente> CadastrarRede(bool ativa)
    {
        var rede = new Cliente { Nome = "Rede", Contrato = SituacaoContrato.Contratado, Ativo = ativa };
        _db.Clientes.Add(rede);
        await _db.SaveChangesAsync();
        return rede;
    }

    private string Data(int dias)
    {
        return _hoje.AddDays(dias).ToString("yyyy-MM-dd");
    }

    private RespostasFixas BlingComContas(string contas)
    {
        return new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("contas/pagar?"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[" + contas + "]}");
            }
            if (url.Contains("contatos/"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":555,\"nome\":\"Fornecedor Beta\",\"numeroDocumento\":\"11222333000181\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });
    }

    [Fact]
    public async Task Sincronizar_atualiza_inclui_e_remove_as_contas_da_janela()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = empresa.Id, ErpId = 10, Vencimento = _hoje.AddDays(5), Valor = 100m, Situacao = SituacaoConta.EmAberto
        });
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = empresa.Id, ErpId = 11, Vencimento = _hoje.AddDays(6), Valor = 50m, Situacao = SituacaoConta.EmAberto
        });
        await _db.SaveChangesAsync();

        string contas = "{\"id\":10,\"situacao\":2,\"vencimento\":\"" + Data(5) + "\",\"valor\":120,\"contato\":{\"id\":555}},"
            + "{\"id\":12,\"situacao\":1,\"vencimento\":\"" + Data(20) + "\",\"valor\":300,\"contato\":{\"id\":555}}";

        await CriarServico(BlingComContas(contas)).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        List<ContaPagarSincronizada> locais = _db.ContasPagar.OrderBy(c => c.ErpId).ToList();
        Assert.Equal(new long[] { 10, 12 }, locais.Select(c => c.ErpId).ToArray());
        Assert.Equal(120m, locais[0].Valor);
        Assert.Equal(SituacaoConta.Pago, locais[0].Situacao);
        Assert.Equal(_hoje.AddDays(20), locais[1].Vencimento);
        Assert.Equal(555, locais[1].ErpContatoId);
        Assert.NotNull(_db.Empresas.Single().UltimaSincronizacaoEm);
    }

    [Fact]
    public async Task Sincronizar_mantem_as_contas_fora_da_janela()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        // Vence daqui a um ano: fora da janela de 90 dias, não some por não vir na lista
        _db.ContasPagar.Add(new ContaPagarSincronizada
        {
            EmpresaId = empresa.Id, ErpId = 30, Vencimento = _hoje.AddDays(365), Valor = 10m, Situacao = SituacaoConta.EmAberto
        });
        await _db.SaveChangesAsync();

        await CriarServico(BlingComContas("")).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        Assert.Single(_db.ContasPagar.Where(c => c.ErpId == 30));
    }

    [Fact]
    public async Task Executar_so_sincroniza_empresas_conectadas_de_redes_que_processam()
    {
        Cliente ativa = await CadastrarRede(true);
        Cliente desativada = await CadastrarRede(false);
        Empresa conectada = await CadastrarEmpresa(ativa, "98765432000110", true);
        Empresa semBling = await CadastrarEmpresa(ativa, "11222333000181", false);
        Empresa daRedeDesativada = await CadastrarEmpresa(desativada, "33444555000199", true);

        await CriarServico(BlingComContas("")).ExecutarAsync(CancellationToken.None);

        Assert.NotNull(_db.Empresas.Single(e => e.Id == conectada.Id).UltimaSincronizacaoEm);
        Assert.Null(_db.Empresas.Single(e => e.Id == semBling.Id).UltimaSincronizacaoEm);
        Assert.Null(_db.Empresas.Single(e => e.Id == daRedeDesativada.Id).UltimaSincronizacaoEm);
    }

    [Fact]
    public async Task Executar_registra_falha_quando_o_Bling_recusa_a_renovacao_e_segue_para_a_proxima()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa expirada = await CadastrarEmpresa(rede, "98765432000110", true);
        expirada.ErpTokenExpiraEm = DateTime.UtcNow.AddHours(-1);
        Empresa outra = await CadastrarEmpresa(rede, "11222333000181", true);
        await _db.SaveChangesAsync();

        var respostas = new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("oauth/token"))
            {
                return RespostasFixas.Json(HttpStatusCode.BadRequest, "{\"error\":{\"type\":\"invalid_grant\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).ExecutarAsync(CancellationToken.None);

        FalhaProcessamento falha = Assert.Single(_db.Falhas);
        Assert.Equal(expirada.Id, falha.EmpresaId);
        Assert.Equal(EtapaFalha.RenovacaoToken, falha.Etapa);
        Assert.NotNull(_db.Empresas.Single(e => e.Id == outra.Id).UltimaSincronizacaoEm);
    }

    [Fact]
    public async Task Sincronizar_com_token_revogado_renova_uma_vez_e_segue()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        int renovacoes = 0;
        var respostas = new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("oauth/token"))
            {
                renovacoes = renovacoes + 1;
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"access_token\":\"access-novo\",\"refresh_token\":\"refresh-novo\",\"expires_in\":21600}");
            }
            if (requisicao.Headers.Authorization?.Parameter != "access-novo")
            {
                return RespostasFixas.Json(HttpStatusCode.Unauthorized, "{\"error\":{\"type\":\"invalid_token\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).ExecutarAsync(CancellationToken.None);

        Assert.Equal(1, renovacoes);
        Assert.NotNull(_db.Empresas.Single(e => e.Id == empresa.Id).UltimaSincronizacaoEm);
        Assert.Empty(_db.Falhas);
    }

    // ---------- contas a receber (fluxo de caixa) ----------

    [Fact]
    public async Task Sincronizar_traz_as_contas_a_receber_com_o_nome_do_cliente()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        _db.ContasReceber.Add(new ContaReceberSincronizada { EmpresaId = empresa.Id, ErpId = 50, Vencimento = _hoje.AddDays(2), Valor = 10m, Situacao = SituacaoConta.EmAberto });
        _db.ContasReceber.Add(new ContaReceberSincronizada { EmpresaId = empresa.Id, ErpId = 51, Vencimento = _hoje.AddDays(3), Valor = 20m, Situacao = SituacaoConta.EmAberto });
        await _db.SaveChangesAsync();
        string receber = "{\"id\":50,\"situacao\":2,\"vencimento\":\"" + Data(2) + "\",\"valor\":15,\"contato\":{\"id\":700,\"nome\":\"OFICINA DO ZE\"}},"
            + "{\"id\":52,\"situacao\":1,\"vencimento\":\"" + Data(10) + "\",\"valor\":800,\"contato\":{\"id\":701}},"
            // Fora da janela (o filtro da API pode não valer): ignorada
            + "{\"id\":53,\"situacao\":1,\"vencimento\":\"" + Data(400) + "\",\"valor\":5,\"contato\":{\"id\":700}}";
        var respostas = new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("contas/receber?"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[" + receber + "]}");
            }
            if (url.Contains("contatos/701"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":701,\"nome\":\"AUTO PECAS BETA\",\"numeroDocumento\":\"11222333000181\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        List<ContaReceberSincronizada> contas = _db.ContasReceber.OrderBy(c => c.ErpId).ToList();
        Assert.Equal(new long[] { 50, 52 }, contas.Select(c => c.ErpId).ToArray());
        Assert.Equal(15m, contas[0].Valor);
        Assert.Equal(SituacaoConta.Pago, contas[0].Situacao);
        Assert.Equal("OFICINA DO ZE", contas[0].ClienteNome);
        Assert.Equal("AUTO PECAS BETA", contas[1].ClienteNome);
    }

    [Fact]
    public async Task Sem_o_escopo_de_contas_a_receber_as_contas_a_pagar_seguem()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        string pagar = "{\"id\":10,\"situacao\":1,\"vencimento\":\"" + Data(5) + "\",\"valor\":120,\"contato\":{\"id\":555}}";
        var respostas = new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("contas/receber?"))
            {
                return RespostasFixas.Json(HttpStatusCode.Forbidden, "{\"error\":{\"type\":\"insufficient_scope\"}}");
            }
            if (url.Contains("contas/pagar?"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[" + pagar + "]}");
            }
            if (url.Contains("contatos/"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":555,\"nome\":\"Fornecedor Beta\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).ExecutarAsync(CancellationToken.None);

        Assert.Single(_db.ContasPagar);
        Assert.Empty(_db.ContasReceber);
        Assert.NotNull(_db.Empresas.Single().UltimaSincronizacaoEm);
        Assert.Empty(_db.Falhas);
    }

    [Fact]
    public async Task Rede_sem_fluxo_de_caixa_nao_consulta_contas_a_receber()
    {
        Cliente rede = await CadastrarRede(true);
        rede.MostrarFluxoCaixa = false;
        await _db.SaveChangesAsync();
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        RespostasFixas respostas = BlingComContas("");

        await CriarServico(respostas).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        Assert.DoesNotContain(respostas.Chamadas, c => c.Contains("contas/receber"));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Fluxo_de_caixa_do_cliente_final_vale_no_lugar_do_da_rede(bool daRede, bool doClienteFinal)
    {
        Cliente rede = await CadastrarRede(true);
        rede.EhBpo = true;
        rede.MostrarFluxoCaixa = daRede;
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        empresa.ClienteFinal = new ClienteFinal { ClienteId = rede.Id, Nome = "Auto Peças Alfa", MostrarFluxoCaixa = doClienteFinal };
        await _db.SaveChangesAsync();
        RespostasFixas respostas = BlingComContas("");

        await CriarServico(respostas).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        Assert.Equal(doClienteFinal, respostas.Chamadas.Any(c => c.Contains("contas/receber")));
    }

    [Fact]
    public async Task Conta_paga_no_Bling_fica_paga_e_nao_e_removida()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = empresa.Id, ErpId = 20, Vencimento = _hoje.AddDays(3), Valor = 645m, Situacao = SituacaoConta.EmAberto });
        await _db.SaveChangesAsync();
        // O Bling só devolve a paga quando a consulta pede situacoes[]=2
        var respostas = new RespostasFixas(requisicao =>
        {
            string url = Uri.UnescapeDataString(requisicao.RequestUri!.ToString());
            if (url.Contains("contas/pagar?"))
            {
                if (!url.Contains("situacoes[]=2"))
                {
                    return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
                }
                return RespostasFixas.Json(HttpStatusCode.OK,
                    "{\"data\":[{\"id\":20,\"situacao\":2,\"vencimento\":\"" + Data(3) + "\",\"valor\":645,\"contato\":{\"id\":555}}]}");
            }
            if (url.Contains("contatos/"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":555,\"nome\":\"Kappa\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        ContaPagarSincronizada conta = Assert.Single(_db.ContasPagar.Where(c => c.EmpresaId == empresa.Id));
        Assert.Equal(SituacaoConta.Pago, conta.Situacao);
        string consulta = Uri.UnescapeDataString(respostas.Chamadas.First(c => c.Contains("contas/pagar?")));
        for (int situacao = 1; situacao <= 5; situacao++)
        {
            Assert.Contains("situacoes[]=" + situacao, consulta);
        }
    }

    [Fact]
    public async Task Sincronizar_uma_rede_so_mexe_nas_empresas_dela()
    {
        Cliente alfa = await CadastrarRede(true);
        Cliente beta = await CadastrarRede(true);
        Empresa daAlfa = await CadastrarEmpresa(alfa, "98765432000110", true);
        Empresa daBeta = await CadastrarEmpresa(beta, "11222333000181", true);

        await CriarServico(BlingComContas("")).ExecutarRedeAsync(alfa.Id, CancellationToken.None);

        Assert.NotNull(_db.Empresas.Single(e => e.Id == daAlfa.Id).UltimaSincronizacaoEm);
        Assert.Null(_db.Empresas.Single(e => e.Id == daBeta.Id).UltimaSincronizacaoEm);
    }

    [Fact]
    public async Task Sincronizar_pelo_botao_renova_a_lista_de_categorias_e_o_job_respeita_o_dia()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        // Lista atualizada há uma hora: o job automático não busca de novo
        _db.Categorias.Add(new CategoriaFinanceira { EmpresaId = empresa.Id, ErpId = 1, Descricao = "Antiga", Tipo = 1, AtualizadaEm = DateTime.UtcNow.AddHours(-1) });
        await _db.SaveChangesAsync();

        RespostasFixas automatico = BlingComContas("");
        await CriarServico(automatico).ExecutarAsync(CancellationToken.None);
        Assert.DoesNotContain(automatico.Chamadas, c => c.Contains("categorias"));

        RespostasFixas botao = BlingComContas("");
        await CriarServico(botao).ExecutarRedeAsync(rede.Id, CancellationToken.None);
        Assert.Contains(botao.Chamadas, c => c.Contains("categorias"));
    }

    [Fact]
    public async Task Sincronizar_guarda_a_forma_de_pagamento_das_contas_e_a_lista_de_formas()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        string contas = "{\"id\":10,\"situacao\":1,\"vencimento\":\"" + Data(5) + "\",\"valor\":130,\"contato\":{\"id\":555},\"formaPagamento\":{\"id\":41}},"
            + "{\"id\":11,\"situacao\":1,\"vencimento\":\"" + Data(6) + "\",\"valor\":50,\"contato\":{\"id\":555},\"formaPagamento\":{\"id\":0}}";
        var respostas = new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("contas/pagar?"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[" + contas + "]}");
            }
            if (url.Contains("formas-pagamentos"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":["
                    + "{\"id\":41,\"descricao\":\"Débito em conta\",\"tipoPagamento\":99,\"situacao\":1},"
                    + "{\"id\":42,\"descricao\":\"Boleto\",\"tipoPagamento\":15,\"situacao\":1}]}");
            }
            if (url.Contains("contatos/"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":555,\"nome\":\"Fornecedor Beta\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        Assert.Equal(41, _db.ContasPagar.Single(c => c.ErpId == 10).FormaPagamentoErpId);
        Assert.Null(_db.ContasPagar.Single(c => c.ErpId == 11).FormaPagamentoErpId);
        Assert.Equal(GruposFormaPagamento.DebitoAutomatico, _db.FormasPagamento.Single(f => f.ErpId == 41).Grupo);
        Assert.Equal(GruposFormaPagamento.Boleto, _db.FormasPagamento.Single(f => f.ErpId == 42).Grupo);
    }

    [Fact]
    public async Task Conta_que_mudou_no_Bling_tem_a_categoria_conferida_de_novo()
    {
        Cliente rede = await CadastrarRede(true);
        Empresa empresa = await CadastrarEmpresa(rede, "98765432000110", true);
        // Conferidas há 6 horas: dentro do prazo de reconferência (1 dia)
        DateTime conferidaHaPouco = DateTime.UtcNow.AddHours(-6);
        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = empresa.Id, ErpId = 10, Vencimento = _hoje.AddDays(5), Valor = 100m, Situacao = SituacaoConta.EmAberto, CategoriaErpId = 7, CategoriaConferidaEm = conferidaHaPouco });
        _db.ContasPagar.Add(new ContaPagarSincronizada { EmpresaId = empresa.Id, ErpId = 11, Vencimento = _hoje.AddDays(6), Valor = 50m, Situacao = SituacaoConta.EmAberto, CategoriaErpId = 7, CategoriaConferidaEm = conferidaHaPouco });
        await _db.SaveChangesAsync();
        // A 10 mudou de valor; a 11 veio igual
        string contas = "{\"id\":10,\"situacao\":1,\"vencimento\":\"" + Data(5) + "\",\"valor\":130,\"contato\":{\"id\":555}},"
            + "{\"id\":11,\"situacao\":1,\"vencimento\":\"" + Data(6) + "\",\"valor\":50,\"contato\":{\"id\":555}}";
        var respostas = new RespostasFixas(requisicao =>
        {
            string url = requisicao.RequestUri!.ToString();
            if (url.Contains("contas/pagar?"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[" + contas + "]}");
            }
            if (url.Contains("contas/pagar/10"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":10,\"situacao\":1,\"vencimento\":\"" + Data(5) + "\",\"valor\":130,\"categoria\":{\"id\":8}}}");
            }
            if (url.Contains("contatos/"))
            {
                return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":{\"id\":555,\"nome\":\"Fornecedor Beta\"}}");
            }
            return RespostasFixas.Json(HttpStatusCode.OK, "{\"data\":[]}");
        });

        await CriarServico(respostas).SincronizarEmpresaAsync(empresa, CancellationToken.None);

        Assert.Equal(8, _db.ContasPagar.Single(c => c.ErpId == 10).CategoriaErpId);
        Assert.Equal(7, _db.ContasPagar.Single(c => c.ErpId == 11).CategoriaErpId);
        Assert.DoesNotContain(respostas.Chamadas, c => c.EndsWith("contas/pagar/11"));
    }
}
