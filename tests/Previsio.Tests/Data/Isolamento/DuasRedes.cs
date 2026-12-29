using Previsio.Core.Entidades;
using Previsio.Data;

namespace Previsio.Tests.Data.Isolamento;

/// <summary>
/// Duas redes (A e B) com um registro de cada entidade que pertence a uma rede, gravadas em modo
/// sistema. Guarda o id de cada registro por entidade e por rede.
/// </summary>
public class DuasRedes
{
    public Cliente RedeA { get; } = new Cliente();
    public Cliente RedeB { get; } = new Cliente();
    public Empresa EmpresaA { get; private set; } = null!;
    public Empresa EmpresaB { get; private set; } = null!;
    public Dictionary<string, int> DaRedeA { get; } = new Dictionary<string, int>();
    public Dictionary<string, int> DaRedeB { get; } = new Dictionary<string, int>();

    /// <summary>O id do registro de cada entidade, por nome, na ordem da consulta do teste.</summary>
    public static readonly Dictionary<string, Func<PrevisioDbContext, IQueryable<int>>> Consultas =
        new Dictionary<string, Func<PrevisioDbContext, IQueryable<int>>>
        {
            { "Cliente", db => db.Clientes.Select(x => x.Id) },
            { "Empresa", db => db.Empresas.Select(x => x.Id) },
            { "ClienteFinal", db => db.ClientesFinais.Select(x => x.Id) },
            { "ClienteDaCarteira", db => db.ClientesDaCarteira.Select(x => x.ClienteFinalId) },
            { "Usuario", db => db.Usuarios.Select(x => x.Id) },
            { "Assinatura", db => db.Assinaturas.Select(x => x.Id) },
            { "Fatura", db => db.Faturas.Select(x => x.Id) },
            { "NotaFiscal", db => db.NotasFiscais.Select(x => x.Id) },
            { "ParcelaNota", db => db.ParcelasNota.Select(x => x.Id) },
            { "NotaSoPdf", db => db.NotasSoPdf.Select(x => x.Id) },
            { "ContaPagarSincronizada", db => db.ContasPagar.Select(x => x.Id) },
            { "ContaReceberSincronizada", db => db.ContasReceber.Select(x => x.Id) },
            { "CategoriaFinanceira", db => db.Categorias.Select(x => x.Id) },
            { "RegraCategoria", db => db.RegrasCategoria.Select(x => x.Id) },
            { "FormaPagamento", db => db.FormasPagamento.Select(x => x.Id) },
            { "RegraFormaPagamento", db => db.RegrasFormaPagamento.Select(x => x.Id) },
            { "FornecedorErp", db => db.FornecedoresErp.Select(x => x.Id) },
            { "FalhaProcessamento", db => db.Falhas.Select(x => x.Id) },
            { "Aviso", db => db.Avisos.Select(x => x.Id) },
            { "AdiamentoFila", db => db.AdiamentosFila.Select(x => x.Id) },
            { "EmailIgnorado", db => db.EmailsIgnorados.Select(x => x.Id) },
            { "EnvioWhatsApp", db => db.EnviosWhatsApp.Select(x => x.Id) }
        };

    public static IEnumerable<object[]> Entidades()
    {
        foreach (string nome in Consultas.Keys)
        {
            yield return new object[] { nome };
        }
    }

    /// <summary>Grava as duas redes. O contexto precisa estar em modo sistema (ou sem filtro).</summary>
    public void Gravar(PrevisioDbContext db)
    {
        var plano = new Plano();
        plano.Nome = "Plano do teste";
        plano.Ativo = true;
        db.Planos.Add(plano);
        db.SaveChanges();

        Rede(db, RedeA, "Rede A", "11222333000181", plano, DaRedeA);
        EmpresaA = db.Empresas.Single(e => e.ClienteId == RedeA.Id);
        Rede(db, RedeB, "Rede B", "11444777000161", plano, DaRedeB);
        EmpresaB = db.Empresas.Single(e => e.ClienteId == RedeB.Id);
    }

    private static void Rede(PrevisioDbContext db, Cliente rede, string nome, string cnpj, Plano plano, Dictionary<string, int> ids)
    {
        rede.Nome = nome;
        rede.Ativo = true;
        db.Clientes.Add(rede);
        db.SaveChanges();
        ids["Cliente"] = rede.Id;
        string sufixo = rede.Id.ToString();

        var empresa = new Empresa();
        empresa.ClienteId = rede.Id;
        empresa.Nome = "Loja " + nome;
        empresa.Cnpj = cnpj;
        db.Empresas.Add(empresa);

        var final = new ClienteFinal();
        final.ClienteId = rede.Id;
        final.Nome = "Cliente final " + nome;
        db.ClientesFinais.Add(final);

        var usuario = new Usuario();
        usuario.Nome = "Gestor " + nome;
        usuario.Email = "gestor" + sufixo + "@rede.com";
        usuario.SenhaHash = "x";
        usuario.Perfil = PerfilUsuario.Gestor;
        usuario.ClienteId = rede.Id;
        db.Usuarios.Add(usuario);
        db.ClientesDaCarteira.Add(new ClienteDaCarteira { Usuario = usuario, ClienteFinal = final });

        var assinatura = new Assinatura();
        assinatura.ClienteId = rede.Id;
        assinatura.PlanoId = plano.Id;
        assinatura.GatewayAssinaturaId = "sub_" + sufixo;
        db.Assinaturas.Add(assinatura);
        db.SaveChanges();

        var fatura = new Fatura();
        fatura.AssinaturaId = assinatura.Id;
        fatura.ClienteId = rede.Id;
        fatura.GatewayCobrancaId = "pay_" + sufixo;
        db.Faturas.Add(fatura);

        var nota = new NotaFiscal();
        nota.ClienteId = rede.Id;
        nota.EmpresaId = empresa.Id;
        nota.ChaveAcesso = "chave" + sufixo;
        db.NotasFiscais.Add(nota);
        db.SaveChanges();

        var parcela = new ParcelaNota();
        parcela.NotaFiscalId = nota.Id;
        parcela.NumeroParcela = "001";
        db.ParcelasNota.Add(parcela);

        var pdf = new NotaSoPdf();
        pdf.ClienteId = rede.Id;
        db.NotasSoPdf.Add(pdf);

        var pagar = new ContaPagarSincronizada();
        pagar.EmpresaId = empresa.Id;
        pagar.ErpId = 1;
        db.ContasPagar.Add(pagar);

        var receber = new ContaReceberSincronizada();
        receber.EmpresaId = empresa.Id;
        receber.ErpId = 1;
        db.ContasReceber.Add(receber);

        var categoria = new CategoriaFinanceira();
        categoria.EmpresaId = empresa.Id;
        categoria.ErpId = 1;
        db.Categorias.Add(categoria);

        var regraCategoria = new RegraCategoria();
        regraCategoria.ClienteId = rede.Id;
        regraCategoria.CnpjFornecedor = "99888777000166";
        db.RegrasCategoria.Add(regraCategoria);

        var forma = new FormaPagamento();
        forma.EmpresaId = empresa.Id;
        forma.ErpId = 1;
        db.FormasPagamento.Add(forma);

        var regraForma = new RegraFormaPagamento();
        regraForma.ClienteId = rede.Id;
        regraForma.CnpjFornecedor = "99888777000166";
        db.RegrasFormaPagamento.Add(regraForma);

        var fornecedor = new FornecedorErp();
        fornecedor.EmpresaId = empresa.Id;
        fornecedor.ErpContatoId = 1;
        db.FornecedoresErp.Add(fornecedor);

        var falha = new FalhaProcessamento();
        falha.ClienteId = rede.Id;
        db.Falhas.Add(falha);

        var aviso = new Aviso();
        aviso.ClienteId = rede.Id;
        aviso.EmpresaId = empresa.Id;
        aviso.Chave = "aviso" + sufixo;
        db.Avisos.Add(aviso);

        var adiamento = new AdiamentoFila();
        adiamento.ClienteId = rede.Id;
        adiamento.EmpresaId = empresa.Id;
        adiamento.Chave = "adiamento" + sufixo;
        db.AdiamentosFila.Add(adiamento);

        var ignorado = new EmailIgnorado();
        ignorado.ClienteId = rede.Id;
        db.EmailsIgnorados.Add(ignorado);
        db.SaveChanges();

        var envio = new EnvioWhatsApp();
        envio.ClienteId = rede.Id;
        envio.UsuarioId = usuario.Id;
        db.EnviosWhatsApp.Add(envio);
        db.SaveChanges();

        ids["Empresa"] = empresa.Id;
        ids["ClienteFinal"] = final.Id;
        ids["ClienteDaCarteira"] = final.Id;
        ids["Usuario"] = usuario.Id;
        ids["Assinatura"] = assinatura.Id;
        ids["Fatura"] = fatura.Id;
        ids["NotaFiscal"] = nota.Id;
        ids["ParcelaNota"] = parcela.Id;
        ids["NotaSoPdf"] = pdf.Id;
        ids["ContaPagarSincronizada"] = pagar.Id;
        ids["ContaReceberSincronizada"] = receber.Id;
        ids["CategoriaFinanceira"] = categoria.Id;
        ids["RegraCategoria"] = regraCategoria.Id;
        ids["FormaPagamento"] = forma.Id;
        ids["RegraFormaPagamento"] = regraForma.Id;
        ids["FornecedorErp"] = fornecedor.Id;
        ids["FalhaProcessamento"] = falha.Id;
        ids["Aviso"] = aviso.Id;
        ids["AdiamentoFila"] = adiamento.Id;
        ids["EmailIgnorado"] = ignorado.Id;
        ids["EnvioWhatsApp"] = envio.Id;
    }
}
