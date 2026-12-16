using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Infra.Seguranca;
using Previsio.Tests.Core.Sefaz;

namespace Previsio.Tests.Apoio;

/// <summary>
/// A caixa única do Previsio montada como na API: filtro global ligado, job sem usuário, cada e-mail
/// processado no escopo da rede do código. A "caixa" é uma sessão IMAP de teste.
/// </summary>
public class CenarioEncaminhamento : IDisposable
{
    public const string Endereco = "notas@previsio.softioconsultoria.com.br";
    public const string CnpjLoja = "11222333000262";

    public string Banco { get; } = BancoComFiltro.NovoNome();
    public SessaoImapDeTeste Caixa { get; } = new SessaoImapDeTeste();
    public RelogioDeTeste Relogio { get; } = new RelogioDeTeste();
    public ProtetorSegredos Protetor { get; } = new ProtetorSegredos(new EphemeralDataProtectionProvider());
    public CaixaPrevisioOptions Opcoes { get; } = new CaixaPrevisioOptions();
    private readonly ServiceProvider _provedor;

    public CenarioEncaminhamento()
    {
        Opcoes.Endereco = Endereco;
        Opcoes.Host = "imap.softio.com.br";
        Opcoes.Usuario = Endereco;
        Opcoes.Senha = "senha-da-soft-io";

        var servicos = new ServiceCollection();
        servicos.AddLogging();
        servicos.AddScoped<IEscopoDados>(_ => EscopoDados.SemUsuario());
        servicos.AddScoped(p => BancoComFiltro.Criar((EscopoDados)p.GetRequiredService<IEscopoDados>(), Banco));
        servicos.AddScoped(typeof(IRepositorio<>), typeof(Repositorio<>));
        servicos.AddScoped<ExecutorPorRede>();
        servicos.AddScoped(p => ServicosDeTeste.LeituraEmailService(p.GetRequiredService<PrevisioDbContext>(), Caixa, Protetor));
        servicos.AddScoped(p => new CaixaPrevisioConfiguracaoService(
            p.GetRequiredService<IRepositorio<CaixaPrevisio>>(),
            p.GetRequiredService<IRepositorio<ConfiguracaoSaas>>(),
            Protetor, Options.Create(Opcoes), Relogio));
        servicos.AddScoped(p => new CaixaPrevisioService(
            Caixa,
            p.GetRequiredService<CaixaPrevisioConfiguracaoService>(),
            p.GetRequiredService<IRepositorio<CaixaPrevisio>>(),
            p.GetRequiredService<IRepositorio<Cliente>>(),
            p.GetRequiredService<IEscopoDados>(),
            p.GetRequiredService<ExecutorPorRede>(),
            Relogio,
            NullLogger<CaixaPrevisioService>.Instance));
        _provedor = servicos.BuildServiceProvider();
    }

    /// <summary>Roda a leitura da caixa do Previsio como o job (escopo sem usuário).</summary>
    public async Task LerAsync()
    {
        using IServiceScope job = _provedor.CreateScope();
        await job.ServiceProvider.GetRequiredService<CaixaPrevisioService>().LerAsync(CancellationToken.None);
    }

    /// <summary>Entrega um e-mail como o Email Worker (requisição sem usuário).</summary>
    public async Task<string> ReceberAsync(EmailRecebido email, string? destinatario)
    {
        using IServiceScope requisicao = _provedor.CreateScope();
        return await requisicao.ServiceProvider.GetRequiredService<CaixaPrevisioService>()
            .ReceberAsync(email, destinatario, CancellationToken.None);
    }

    /// <summary>Um escopo como o de uma requisição sem login (para montar controllers).</summary>
    public IServiceScope NovoEscopo()
    {
        return _provedor.CreateScope();
    }

    /// <summary>Salva o servidor na tela "Caixa do Previsio", como o admin da Soft.IO.</summary>
    public async Task<Resultado<CaixaPrevisioConfiguracaoDto>> SalvarTelaAsync(DadosCaixaPrevisioDto dados)
    {
        using IServiceScope escopo = _provedor.CreateScope();
        return await escopo.ServiceProvider.GetRequiredService<CaixaPrevisioConfiguracaoService>()
            .SalvarAsync(dados, CancellationToken.None);
    }

    /// <summary>Um contexto em modo sistema para preparar e conferir os dados.</summary>
    public PrevisioDbContext Sistema()
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        escopo.UsarSistema();
        return BancoComFiltro.Criar(escopo, Banco);
    }

    /// <summary>Rede sem caixa de e-mail (só o código do encaminhamento) e a loja do XML de exemplo.</summary>
    public Cliente Rede(string nome, string codigo)
    {
        using PrevisioDbContext db = Sistema();
        var rede = new Cliente();
        rede.Nome = nome;
        rede.CodigoEncaminhamento = codigo;
        db.Clientes.Add(rede);
        db.SaveChanges();
        var loja = new Empresa();
        loja.ClienteId = rede.Id;
        loja.Nome = "Loja " + nome;
        loja.Cnpj = CnpjLoja;
        db.Empresas.Add(loja);
        db.SaveChanges();
        return rede;
    }

    public static EmailRecebido Email(long uid, string destinatario, bool entrega = true)
    {
        var email = new EmailRecebido();
        email.Uid = uid;
        email.MensagemId = "msg-" + uid + "@fornecedor.com.br";
        email.De = "Alfa <nf@alfa.com.br>";
        email.Remetente = "nf@alfa.com.br";
        email.NomeRemetente = "Alfa";
        email.Assunto = "NF-e 92001";
        email.Corpo = "Segue.";
        if (entrega)
        {
            // Encaminhamento automático: o "Para" é o e-mail original do cliente; a entrega diz a caixa
            email.Destinatarios.Add(destinatario);
            email.Destinatarios.Add("compras@cliente.com.br");
        }
        else
        {
            email.Destinatarios.Add(destinatario);
        }
        var arquivo = new ArquivoDoEmail();
        arquivo.Nome = "nfe.xml";
        arquivo.Tipo = "application/xml";
        arquivo.Conteudo = XmlExemplo();
        email.Arquivos.Add(arquivo);
        return email;
    }

    public static byte[] XmlExemplo()
    {
        return File.ReadAllBytes(ChaveETextoPdfTests.Exemplo("nfe-92001.xml"));
    }

    public void Dispose()
    {
        _provedor.Dispose();
    }
}
