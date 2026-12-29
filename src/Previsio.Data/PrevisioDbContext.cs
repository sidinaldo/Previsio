using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Data;

public class PrevisioDbContext : DbContext
{
    private readonly IEscopoDados? _escopo;

    // Sem escopo (migrations, ferramentas de design e os testes antigos): sem filtro de rede.
    // A API sempre usa o outro construtor, com o escopo da requisição ou do job.
    public PrevisioDbContext(DbContextOptions<PrevisioDbContext> options) : base(options)
    {
    }

    public PrevisioDbContext(DbContextOptions<PrevisioDbContext> options, IEscopoDados escopo) : base(options)
    {
        _escopo = escopo;
    }

    /// <summary>Filtro de rede desligado (admin, trecho de sistema declarado ou contexto sem escopo).</summary>
    public bool FiltroDeRedeDesligado
    {
        get
        {
            if (_escopo == null)
            {
                return true;
            }
            return _escopo.VeTodasAsRedes;
        }
    }

    /// <summary>A rede visível; 0 (nenhum id real) quando não há rede, e aí nada aparece.</summary>
    public int RedeDoFiltro
    {
        get
        {
            if (_escopo == null)
            {
                return 0;
            }
            int? clienteId = _escopo.ClienteId;
            if (clienteId.HasValue)
            {
                return clienteId.Value;
            }
            return 0;
        }
    }

    /// <summary>Sem recorte por carteira (o normal: só quem é da equipe do BPO com acesso restrito tem).</summary>
    public bool CarteiraDesligada
    {
        get { return _escopo == null || _escopo.VeTodasAsRedes || _escopo.Carteira == null; }
    }

    /// <summary>Os clientes finais visíveis quando há recorte por carteira.</summary>
    public List<int> CarteiraDoFiltro
    {
        get
        {
            if (_escopo == null || _escopo.Carteira == null)
            {
                return new List<int>();
            }
            return _escopo.Carteira.ToList();
        }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Filtro de rede nos dois lados (a empresa e o que pende dela): o aviso do EF não se aplica
        optionsBuilder.ConfigureWarnings(avisos => avisos.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
    }

    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<ClienteDaCarteira> ClientesDaCarteira => Set<ClienteDaCarteira>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<ClienteFinal> ClientesFinais => Set<ClienteFinal>();
    public DbSet<CaixaPrevisio> CaixasPrevisio => Set<CaixaPrevisio>();
    public DbSet<ConfiguracaoSaas> ConfiguracoesSaas => Set<ConfiguracaoSaas>();
    public DbSet<Plano> Planos => Set<Plano>();
    public DbSet<Assinatura> Assinaturas => Set<Assinatura>();
    public DbSet<Fatura> Faturas => Set<Fatura>();
    public DbSet<EventoGateway> EventosGateway => Set<EventoGateway>();
    public DbSet<NotaFiscal> NotasFiscais => Set<NotaFiscal>();
    public DbSet<ParcelaNota> ParcelasNota => Set<ParcelaNota>();
    public DbSet<ContaPagarSincronizada> ContasPagar => Set<ContaPagarSincronizada>();
    public DbSet<ContaReceberSincronizada> ContasReceber => Set<ContaReceberSincronizada>();
    public DbSet<CategoriaFinanceira> Categorias => Set<CategoriaFinanceira>();
    public DbSet<RegraCategoria> RegrasCategoria => Set<RegraCategoria>();
    public DbSet<FormaPagamento> FormasPagamento => Set<FormaPagamento>();
    public DbSet<RegraFormaPagamento> RegrasFormaPagamento => Set<RegraFormaPagamento>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<FalhaProcessamento> Falhas => Set<FalhaProcessamento>();
    public DbSet<Aviso> Avisos => Set<Aviso>();
    public DbSet<AdiamentoFila> AdiamentosFila => Set<AdiamentoFila>();
    public DbSet<NotaSoPdf> NotasSoPdf => Set<NotaSoPdf>();
    public DbSet<FornecedorErp> FornecedoresErp => Set<FornecedorErp>();
    public DbSet<EmailIgnorado> EmailsIgnorados => Set<EmailIgnorado>();
    public DbSet<EnvioWhatsApp> EnviosWhatsApp => Set<EnvioWhatsApp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        AplicarFiltroDeRede(modelBuilder);

        modelBuilder.Entity<Cliente>(entidade =>
        {
            entidade.ToTable("clientes");
            entidade.Property(c => c.ConferenciaToleranciaValor).HasPrecision(18, 2);
            entidade.Property(c => c.Nome).HasMaxLength(200).IsRequired();
            // Redes que já existiam começam com o padrão de 10%
            entidade.Property(c => c.LimiteDesvioPercentual).HasDefaultValue(10);
            entidade.HasOne(c => c.Plano).WithMany().HasForeignKey(c => c.PlanoId).OnDelete(DeleteBehavior.Restrict);
            entidade.Property(c => c.ImapHost).HasMaxLength(200);
            entidade.Property(c => c.ImapUsuario).HasMaxLength(200);
            entidade.Property(c => c.CodigoEncaminhamento).HasMaxLength(20);
            entidade.HasIndex(c => c.CodigoEncaminhamento).IsUnique();
            entidade.Property(c => c.ImapUltimoErroConexao).HasMaxLength(500);
            entidade.Property(c => c.ErpClientId).HasMaxLength(200);
            entidade.Property(c => c.CategoriaPadrao).HasMaxLength(200);
            entidade.Property(c => c.FormaPagamentoPadrao).HasMaxLength(200);
            entidade.Property(c => c.WhatsAppAntecedenciaDias).HasDefaultValue(1);
            entidade.Property(c => c.FilaTiposDesligados).HasMaxLength(200);
            entidade.Property(c => c.FilaDiasContas).HasDefaultValue(1);
            entidade.Property(c => c.FilaDiasCertificado).HasDefaultValue(30);
        });

        modelBuilder.Entity<Empresa>(entidade =>
        {
            entidade.ToTable("empresas");
            entidade.Property(e => e.Nome).HasMaxLength(200).IsRequired();
            entidade.Property(e => e.Cnpj).HasMaxLength(14).IsRequired();
            entidade.Property(e => e.ImapUltimoErroConexao).HasMaxLength(500);
            entidade.Property(e => e.ErpClientId).HasMaxLength(200);
            entidade.Property(e => e.ImapHost).HasMaxLength(200);
            entidade.Property(e => e.ImapUsuario).HasMaxLength(200);
            entidade.HasIndex(e => new { e.ClienteId, e.Cnpj }).IsUnique();
            entidade.Ignore(e => e.ErpConectado);
            entidade.Ignore(e => e.TemEmailProprio);
            entidade.Ignore(e => e.TemCertificado);
            entidade.Property(e => e.CertificadoTitular).HasMaxLength(300);
            entidade.Property(e => e.Uf).HasMaxLength(2);
            entidade.Property(e => e.SefazBuscaAtiva).HasDefaultValue(true);
            entidade.Property(e => e.SefazUltimoNsu).HasMaxLength(15);
            entidade.Property(e => e.SefazSituacao).HasMaxLength(500);
            entidade.Property(e => e.SefazProblema).HasMaxLength(40);
            entidade.Property(e => e.SaldoInicial).HasPrecision(14, 2);
            entidade.Property(e => e.SaldoInicialData).HasColumnType("date");
            entidade.Ignore(e => e.SaldoInicialInformado);

            entidade.HasOne(e => e.Cliente)
                .WithMany(c => c.Empresas)
                .HasForeignKey(e => e.ClienteId);

            // Cliente final não é apagado (só desativado): o vínculo nunca fica órfão
            entidade.HasOne(e => e.ClienteFinal)
                .WithMany(f => f.Empresas)
                .HasForeignKey(e => e.ClienteFinalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CaixaPrevisio>(entidade =>
        {
            entidade.ToTable("caixa_previsio");
            entidade.Property(c => c.Id).ValueGeneratedNever();
            entidade.Property(c => c.UltimoErroConexao).HasMaxLength(500);
        });

        modelBuilder.Entity<ConfiguracaoSaas>(entidade =>
        {
            entidade.ToTable("configuracoes_saas");
            entidade.HasKey(c => c.Chave);
            entidade.Property(c => c.Chave).HasMaxLength(100);
        });

        modelBuilder.Entity<Plano>(entidade =>
        {
            entidade.ToTable("planos");
            entidade.Property(p => p.Nome).HasMaxLength(100).IsRequired();
            entidade.Property(p => p.PrecoMensal).HasPrecision(18, 2);
            entidade.HasIndex(p => p.Nome).IsUnique();
            // Planos de lançamento: 3 para redes (empresas com várias lojas) e 3 para BPOs financeiros.
            // Preços e limites podem ser ajustados pelo admin na tela de planos.
            DateTime criado = new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc);
            entidade.HasData(
                new Plano { Id = 1, Nome = "Essencial", PrecoMensal = 149m, LimiteCnpjs = 3, LimiteUsuarios = 3, Ativo = true, CriadoEm = criado },
                new Plano { Id = 2, Nome = "Rede", PrecoMensal = 349m, LimiteCnpjs = 10, LimiteUsuarios = 10, Ativo = true, CriadoEm = criado },
                new Plano { Id = 3, Nome = "Rede Plus", PrecoMensal = 699m, Ativo = true, CriadoEm = criado },
                new Plano { Id = 4, Nome = "BPO Start", PrecoMensal = 299m, LimiteCnpjs = 15, LimiteUsuarios = 5, LimiteClientesFinais = 5, Ativo = true, CriadoEm = criado },
                new Plano { Id = 5, Nome = "BPO Pro", PrecoMensal = 790m, LimiteCnpjs = 60, LimiteUsuarios = 20, LimiteClientesFinais = 20, Ativo = true, CriadoEm = criado },
                new Plano { Id = 6, Nome = "BPO Escala", PrecoMensal = 1490m, Ativo = true, CriadoEm = criado });
        });

        modelBuilder.Entity<Assinatura>(entidade =>
        {
            entidade.ToTable("assinaturas");
            entidade.Property(a => a.GatewayClienteId).HasMaxLength(100).IsRequired();
            entidade.Property(a => a.GatewayAssinaturaId).HasMaxLength(100).IsRequired();
            entidade.Property(a => a.Valor).HasPrecision(18, 2);
            entidade.Property(a => a.PagadorDocumento).HasMaxLength(14).IsRequired();
            entidade.Property(a => a.PagadorEmail).HasMaxLength(200).IsRequired();
            entidade.Property(a => a.Situacao).HasConversion<int>();
            // Datas do gateway (dia de Brasília, sem hora)
            entidade.Property(a => a.InadimplenteDesde).HasColumnType("date");
            entidade.Property(a => a.PagaAte).HasColumnType("date");
            entidade.HasIndex(a => a.GatewayAssinaturaId).IsUnique();
            entidade.HasIndex(a => a.ClienteId);
            entidade.HasOne(a => a.Cliente).WithMany().HasForeignKey(a => a.ClienteId);
            // Plano com assinatura não é apagado (só desativado)
            entidade.HasOne(a => a.Plano).WithMany().HasForeignKey(a => a.PlanoId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Fatura>(entidade =>
        {
            entidade.ToTable("faturas");
            entidade.Property(f => f.GatewayCobrancaId).HasMaxLength(100).IsRequired();
            entidade.Property(f => f.Valor).HasPrecision(18, 2);
            entidade.Property(f => f.Vencimento).HasColumnType("date");
            entidade.Property(f => f.PagaEm).HasColumnType("date");
            entidade.Property(f => f.Situacao).HasConversion<int>();
            entidade.Property(f => f.LinkPagamento).HasMaxLength(500);
            entidade.HasIndex(f => f.GatewayCobrancaId).IsUnique();
            entidade.HasIndex(f => new { f.ClienteId, f.Vencimento });
            entidade.HasOne(f => f.Assinatura).WithMany(a => a.Faturas).HasForeignKey(f => f.AssinaturaId);
        });

        modelBuilder.Entity<EventoGateway>(entidade =>
        {
            entidade.ToTable("eventos_gateway");
            entidade.Property(e => e.GatewayEventoId).HasMaxLength(100).IsRequired();
            entidade.Property(e => e.Tipo).HasMaxLength(60).IsRequired();
            entidade.HasIndex(e => e.GatewayEventoId).IsUnique();
        });

        modelBuilder.Entity<ClienteFinal>(entidade =>
        {
            entidade.ToTable("clientes_finais");
            entidade.Property(f => f.Nome).HasMaxLength(200).IsRequired();
            entidade.Property(f => f.DestinoAlertas).HasConversion<int>();
            entidade.Property(f => f.CategoriaPadrao).HasMaxLength(200);
            entidade.Property(f => f.FormaPagamentoPadrao).HasMaxLength(200);
            entidade.HasIndex(f => new { f.ClienteId, f.Nome }).IsUnique();

            entidade.HasOne(f => f.Cliente)
                .WithMany(c => c.ClientesFinais)
                .HasForeignKey(f => f.ClienteId);
        });

        modelBuilder.Entity<ClienteDaCarteira>(entidade =>
        {
            entidade.ToTable("carteiras_usuarios");
            entidade.HasKey(c => new { c.UsuarioId, c.ClienteFinalId });
            entidade.HasOne(c => c.Usuario).WithMany(u => u.Carteira).HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            entidade.HasOne(c => c.ClienteFinal).WithMany().HasForeignKey(c => c.ClienteFinalId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NotaSoPdf>(entidade =>
        {
            entidade.ToTable("notas_so_pdf");
            entidade.Property(n => n.MensagemId).HasMaxLength(300);
            entidade.Property(n => n.Remetente).HasMaxLength(200);
            entidade.Property(n => n.NomeRemetente).HasMaxLength(200);
            entidade.Property(n => n.Assunto).HasMaxLength(300);
            entidade.Property(n => n.OrigemEmail).HasMaxLength(300);
            entidade.Property(n => n.PdfNome).HasMaxLength(200);
            entidade.Property(n => n.ChaveAcesso).HasMaxLength(44);
            entidade.Property(n => n.OrigemChave).HasMaxLength(30);
            entidade.Property(n => n.Motivo).HasMaxLength(500);
            entidade.Property(n => n.ResolvidaPor).HasMaxLength(200);
            entidade.Property(n => n.Observacao).HasMaxLength(500);
            entidade.HasIndex(n => new { n.ClienteId, n.Situacao });
            entidade.HasIndex(n => new { n.ClienteId, n.MensagemId });

            entidade.HasOne(n => n.Cliente).WithMany().HasForeignKey(n => n.ClienteId);
            entidade.HasOne(n => n.EmpresaCaixa).WithMany().HasForeignKey(n => n.EmpresaCaixaId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<NotaFiscal>(entidade =>
        {
            entidade.ToTable("notas_fiscais");
            entidade.Property(n => n.ChaveAcesso).HasMaxLength(44).IsRequired();
            entidade.Property(n => n.Numero).HasMaxLength(20);
            entidade.Property(n => n.Serie).HasMaxLength(5);
            entidade.Property(n => n.CnpjDestinatario).HasMaxLength(14);
            entidade.Property(n => n.CnpjFornecedor).HasMaxLength(14);
            entidade.Property(n => n.NomeFornecedor).HasMaxLength(200);
            entidade.Property(n => n.OrigemEmail).HasMaxLength(300);
            entidade.Property(n => n.ValorTotal).HasPrecision(14, 2);
            entidade.Property(n => n.DataEmissao).HasColumnType("date");
            entidade.Property(n => n.Status).HasConversion<int>();
            entidade.Property(n => n.ResolvidaManualmentePor).HasMaxLength(200);
            entidade.Property(n => n.ObservacaoResolucao).HasMaxLength(500);

            // A mesma nota nunca é processada duas vezes para o mesmo cliente
            entidade.HasIndex(n => new { n.ClienteId, n.ChaveAcesso }).IsUnique();
            entidade.HasIndex(n => n.Status);

            entidade.HasOne(n => n.Empresa)
                .WithMany()
                .HasForeignKey(n => n.EmpresaId);

            entidade.HasOne(n => n.EmpresaCaixa)
                .WithMany()
                .HasForeignKey(n => n.EmpresaCaixaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ParcelaNota>(entidade =>
        {
            entidade.ToTable("parcelas_nota");
            entidade.Property(p => p.NumeroParcela).HasMaxLength(20);
            entidade.Property(p => p.Valor).HasPrecision(14, 2);
            entidade.Property(p => p.Vencimento).HasColumnType("date");

            entidade.HasOne(p => p.NotaFiscal)
                .WithMany(n => n.Parcelas)
                .HasForeignKey(p => p.NotaFiscalId);
        });

        modelBuilder.Entity<ContaPagarSincronizada>(entidade =>
        {
            entidade.ToTable("contas_pagar");
            entidade.Property(c => c.Valor).HasPrecision(14, 2);
            entidade.Property(c => c.Vencimento).HasColumnType("date");
            entidade.HasIndex(c => new { c.EmpresaId, c.ErpId }).IsUnique();
            entidade.HasIndex(c => c.Vencimento);
            entidade.Property(c => c.FornecedorNome).HasMaxLength(200);

            entidade.HasOne(c => c.Empresa)
                .WithMany()
                .HasForeignKey(c => c.EmpresaId);
        });

        modelBuilder.Entity<CategoriaFinanceira>(entidade =>
        {
            entidade.ToTable("categorias_financeiras");
            entidade.Property(c => c.Descricao).HasMaxLength(200);
            entidade.HasIndex(c => new { c.EmpresaId, c.ErpId }).IsUnique();

            entidade.HasOne(c => c.Empresa)
                .WithMany()
                .HasForeignKey(c => c.EmpresaId);
        });

        modelBuilder.Entity<RegraCategoria>(entidade =>
        {
            entidade.ToTable("regras_categoria");
            entidade.Property(r => r.CnpjFornecedor).HasMaxLength(14);
            entidade.Property(r => r.Categoria).HasMaxLength(200);
            // Uma regra geral por fornecedor na rede e uma por fornecedor em cada cliente final do BPO
            entidade.HasIndex(r => new { r.ClienteId, r.CnpjFornecedor }).IsUnique().HasFilter("\"ClienteFinalId\" IS NULL");
            entidade.HasIndex(r => new { r.ClienteFinalId, r.CnpjFornecedor }).IsUnique();
            // Sem o cliente final a regra some: não pode virar regra geral
            entidade.HasOne(r => r.ClienteFinal)
                .WithMany()
                .HasForeignKey(r => r.ClienteFinalId)
                .OnDelete(DeleteBehavior.Cascade);

            entidade.HasOne(r => r.Cliente)
                .WithMany()
                .HasForeignKey(r => r.ClienteId);
        });

        modelBuilder.Entity<FormaPagamento>(entidade =>
        {
            entidade.ToTable("formas_pagamento");
            entidade.Property(f => f.Descricao).HasMaxLength(200);
            entidade.Property(f => f.Grupo).HasMaxLength(30);
            entidade.HasIndex(f => new { f.EmpresaId, f.ErpId }).IsUnique();

            entidade.HasOne(f => f.Empresa)
                .WithMany()
                .HasForeignKey(f => f.EmpresaId);
        });

        modelBuilder.Entity<RegraFormaPagamento>(entidade =>
        {
            entidade.ToTable("regras_forma_pagamento");
            entidade.Property(r => r.CnpjFornecedor).HasMaxLength(14);
            entidade.Property(r => r.Forma).HasMaxLength(200);
            // Uma regra geral por fornecedor na rede e uma por fornecedor em cada cliente final do BPO
            entidade.HasIndex(r => new { r.ClienteId, r.CnpjFornecedor }).IsUnique().HasFilter("\"ClienteFinalId\" IS NULL");
            entidade.HasIndex(r => new { r.ClienteFinalId, r.CnpjFornecedor }).IsUnique();
            // Sem o cliente final a regra some: não pode virar regra geral
            entidade.HasOne(r => r.ClienteFinal)
                .WithMany()
                .HasForeignKey(r => r.ClienteFinalId)
                .OnDelete(DeleteBehavior.Cascade);

            entidade.HasOne(r => r.Cliente)
                .WithMany()
                .HasForeignKey(r => r.ClienteId);
        });

        modelBuilder.Entity<ContaReceberSincronizada>(entidade =>
        {
            entidade.ToTable("contas_receber");
            entidade.Property(c => c.Valor).HasPrecision(14, 2);
            entidade.Property(c => c.Vencimento).HasColumnType("date");
            entidade.HasIndex(c => new { c.EmpresaId, c.ErpId }).IsUnique();
            entidade.HasIndex(c => c.Vencimento);
            entidade.Property(c => c.ClienteNome).HasMaxLength(200);

            entidade.HasOne(c => c.Empresa)
                .WithMany()
                .HasForeignKey(c => c.EmpresaId);
        });

        modelBuilder.Entity<EnvioWhatsApp>(entidade =>
        {
            entidade.ToTable("envios_whatsapp");
            entidade.Property(e => e.Dia).HasColumnType("date");
            entidade.Property(e => e.Tipo).HasConversion<int>();
            entidade.Property(e => e.Situacao).HasConversion<int>();
            entidade.Property(e => e.Erro).HasMaxLength(500);
            // Uma mensagem por usuário, tipo e dia
            entidade.HasIndex(e => new { e.UsuarioId, e.Tipo, e.Dia }).IsUnique();
            entidade.HasIndex(e => new { e.ClienteId, e.Dia });
            entidade.HasOne<Usuario>().WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            entidade.HasOne<Cliente>().WithMany().HasForeignKey(e => e.ClienteId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmailIgnorado>(entidade =>
        {
            entidade.ToTable("emails_ignorados");
            entidade.Property(e => e.MensagemId).HasMaxLength(300);
            entidade.Property(e => e.Remetente).HasMaxLength(200);
            entidade.Property(e => e.NomeRemetente).HasMaxLength(200);
            entidade.Property(e => e.Assunto).HasMaxLength(300);
            entidade.Property(e => e.Corpo).HasMaxLength(4000);
            entidade.Property(e => e.Anexos).HasMaxLength(500);
            entidade.Property(e => e.Motivo).HasMaxLength(300);
            entidade.Property(e => e.PdfNome).HasMaxLength(200);
            entidade.Property(e => e.TratadoPor).HasMaxLength(200);
            entidade.Property(e => e.ResultadoTratamento).HasMaxLength(300);
            entidade.Property(e => e.NumeroNota).HasMaxLength(20);
            entidade.HasIndex(e => new { e.ClienteId, e.LidoEm });
            entidade.HasIndex(e => new { e.ClienteId, e.MensagemId });

            entidade.HasOne(e => e.Cliente)
                .WithMany()
                .HasForeignKey(e => e.ClienteId);
            entidade.HasOne(e => e.EmpresaCaixa)
                .WithMany()
                .HasForeignKey(e => e.EmpresaCaixaId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<FornecedorErp>(entidade =>
        {
            entidade.ToTable("fornecedores_erp");
            entidade.Property(f => f.Nome).HasMaxLength(200).IsRequired();
            entidade.Property(f => f.Documento).HasMaxLength(20);
            entidade.HasIndex(f => new { f.EmpresaId, f.ErpContatoId }).IsUnique();

            entidade.HasOne(f => f.Empresa)
                .WithMany()
                .HasForeignKey(f => f.EmpresaId);
        });

        modelBuilder.Entity<Usuario>(entidade =>
        {
            entidade.ToTable("usuarios");
            entidade.Property(u => u.Nome).HasMaxLength(200).IsRequired();
            entidade.Property(u => u.Email).HasMaxLength(200).IsRequired();
            entidade.Property(u => u.SenhaHash).HasMaxLength(500).IsRequired();
            entidade.Property(u => u.CarimboSeguranca).HasMaxLength(64).IsRequired();
            entidade.Property(u => u.Perfil).HasConversion<int>();
            entidade.Property(u => u.RedefinicaoSenhaHash).HasMaxLength(64);
            entidade.Property(u => u.WhatsAppTelefone).HasMaxLength(13);

            // O e-mail é o login: gravado sempre em minúsculas
            entidade.HasIndex(u => u.Email).IsUnique();
            entidade.HasIndex(u => u.RedefinicaoSenhaHash);

            entidade.HasOne(u => u.Cliente)
                .WithMany()
                .HasForeignKey(u => u.ClienteId);

            entidade.HasOne(u => u.ClienteFinal)
                .WithMany()
                .HasForeignKey(u => u.ClienteFinalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<FalhaProcessamento>(entidade =>
        {
            entidade.ToTable("falhas_processamento");
            entidade.Property(f => f.Etapa).HasConversion<int>();
            entidade.Property(f => f.Mensagem).HasMaxLength(2000).IsRequired();
            entidade.Property(f => f.Metodo).HasMaxLength(10).IsRequired();
            entidade.Property(f => f.Endereco).HasMaxLength(500).IsRequired();
            entidade.Property(f => f.Resposta).HasMaxLength(4000);
            entidade.Property(f => f.NumeroNota).HasMaxLength(20);
            entidade.Property(f => f.ChaveAcesso).HasMaxLength(44);
            entidade.Property(f => f.Fornecedor).HasMaxLength(200);
            entidade.Property(f => f.CnpjFornecedor).HasMaxLength(14);
            entidade.Property(f => f.ValorNota).HasPrecision(14, 2);
            entidade.Property(f => f.NumeroParcela).HasMaxLength(20);
            entidade.Property(f => f.ValorParcela).HasPrecision(14, 2);
            entidade.Property(f => f.VencimentoParcela).HasColumnType("date");
            entidade.Property(f => f.Origem).HasMaxLength(300);

            // A tela lista as falhas do cliente da mais recente para a mais antiga
            entidade.HasIndex(f => new { f.ClienteId, f.OcorridaEm });
            entidade.HasIndex(f => f.NotaFiscalId);
            entidade.HasIndex(f => new { f.ClienteId, f.UidEmail });

            entidade.HasOne<Cliente>()
                .WithMany()
                .HasForeignKey(f => f.ClienteId)
                .OnDelete(DeleteBehavior.Cascade);

            entidade.HasOne(f => f.Empresa)
                .WithMany()
                .HasForeignKey(f => f.EmpresaId)
                .OnDelete(DeleteBehavior.SetNull);

            entidade.HasOne<NotaFiscal>()
                .WithMany()
                .HasForeignKey(f => f.NotaFiscalId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Aviso>(entidade =>
        {
            entidade.ToTable("avisos");
            entidade.Property(a => a.Tipo).HasConversion<int>();
            entidade.Property(a => a.Chave).HasMaxLength(100).IsRequired();
            entidade.Property(a => a.Titulo).HasMaxLength(200).IsRequired();
            entidade.Property(a => a.Mensagem).HasMaxLength(500);
            entidade.Property(a => a.Link).HasMaxLength(200);

            // Um aviso aberto por problema: o mesmo problema só gera aviso novo depois de resolvido
            entidade.HasIndex(a => new { a.ClienteId, a.Chave })
                .IsUnique()
                .HasFilter("\"ResolvidoEm\" IS NULL");

            entidade.HasOne(a => a.Cliente)
                .WithMany()
                .HasForeignKey(a => a.ClienteId);
        });

        modelBuilder.Entity<AdiamentoFila>(entidade =>
        {
            entidade.ToTable("adiamentos_fila");
            entidade.Property(a => a.Chave).HasMaxLength(100).IsRequired();
            entidade.Property(a => a.Motivo).HasMaxLength(200).IsRequired();
            entidade.Property(a => a.Por).HasMaxLength(200);
            entidade.Property(a => a.Ate).HasColumnType("date");
            entidade.HasIndex(a => new { a.ClienteId, a.Chave }).IsUnique();
            entidade.HasOne(a => a.Cliente).WithMany().HasForeignKey(a => a.ClienteId);
        });
    }

    /// <summary>
    /// Isolamento por rede em toda consulta (defesa em profundidade): cada entidade com ClienteId, ou com
    /// EmpresaId (pela rede da empresa), só aparece para a rede do escopo. Plano, EventoGateway, CaixaPrevisio e
    /// ConfiguracaoSaas não pertencem a uma rede e ficam fora. IgnoreQueryFilters não é usado no código: quem precisa ver mais
    /// de uma rede declara IEscopoDados.UsarSistema.
    /// Dentro da rede do BPO, quem só tem acesso à própria carteira (CarteiraDoFiltro) vê apenas o que é das
    /// empresas daqueles clientes finais; o que não tem empresa ou cliente final não aparece para ele.
    /// </summary>
    private void AplicarFiltroDeRede(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cliente>().HasQueryFilter(c => FiltroDeRedeDesligado || c.Id == RedeDoFiltro);

        // Com ClienteId
        modelBuilder.Entity<ClienteDaCarteira>().HasQueryFilter(c => FiltroDeRedeDesligado || c.Usuario!.ClienteId == RedeDoFiltro);
        modelBuilder.Entity<Empresa>().HasQueryFilter(e => FiltroDeRedeDesligado || (e.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (e.ClienteFinalId != null && CarteiraDoFiltro.Contains(e.ClienteFinalId.Value)))));
        modelBuilder.Entity<ClienteFinal>().HasQueryFilter(f => FiltroDeRedeDesligado || (f.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || CarteiraDoFiltro.Contains(f.Id))));
        modelBuilder.Entity<Usuario>().HasQueryFilter(u => FiltroDeRedeDesligado || u.ClienteId == RedeDoFiltro);
        modelBuilder.Entity<Assinatura>().HasQueryFilter(a => FiltroDeRedeDesligado || a.ClienteId == RedeDoFiltro);
        modelBuilder.Entity<Fatura>().HasQueryFilter(f => FiltroDeRedeDesligado || f.ClienteId == RedeDoFiltro);
        modelBuilder.Entity<NotaFiscal>().HasQueryFilter(n => FiltroDeRedeDesligado || (n.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (n.EmpresaId != null && n.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(n.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<NotaSoPdf>().HasQueryFilter(n => FiltroDeRedeDesligado || (n.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || Set<Empresa>().Any(e => e.Id == (n.EmpresaDestinoId ?? n.EmpresaCaixaId) && e.ClienteFinalId != null && CarteiraDoFiltro.Contains(e.ClienteFinalId.Value)))));
        modelBuilder.Entity<RegraCategoria>().HasQueryFilter(r => FiltroDeRedeDesligado || (r.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || r.ClienteFinalId == null || CarteiraDoFiltro.Contains(r.ClienteFinalId.Value))));
        modelBuilder.Entity<RegraFormaPagamento>().HasQueryFilter(r => FiltroDeRedeDesligado || (r.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || r.ClienteFinalId == null || CarteiraDoFiltro.Contains(r.ClienteFinalId.Value))));
        modelBuilder.Entity<FalhaProcessamento>().HasQueryFilter(f => FiltroDeRedeDesligado || (f.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (f.EmpresaId != null && f.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(f.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<Aviso>().HasQueryFilter(a => FiltroDeRedeDesligado || (a.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || Set<Empresa>().Any(e => e.Id == a.EmpresaId && e.ClienteFinalId != null && CarteiraDoFiltro.Contains(e.ClienteFinalId.Value)))));
        modelBuilder.Entity<AdiamentoFila>().HasQueryFilter(a => FiltroDeRedeDesligado || (a.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || Set<Empresa>().Any(e => e.Id == a.EmpresaId && e.ClienteFinalId != null && CarteiraDoFiltro.Contains(e.ClienteFinalId.Value)))));
        modelBuilder.Entity<EmailIgnorado>().HasQueryFilter(e => FiltroDeRedeDesligado || (e.ClienteId == RedeDoFiltro && CarteiraDesligada));
        modelBuilder.Entity<EnvioWhatsApp>().HasQueryFilter(e => FiltroDeRedeDesligado || e.ClienteId == RedeDoFiltro);

        // Só com EmpresaId (ou da nota): pela rede da empresa
        modelBuilder.Entity<ContaPagarSincronizada>().HasQueryFilter(c => FiltroDeRedeDesligado || (c.Empresa!.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (c.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(c.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<ContaReceberSincronizada>().HasQueryFilter(c => FiltroDeRedeDesligado || (c.Empresa!.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (c.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(c.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<CategoriaFinanceira>().HasQueryFilter(c => FiltroDeRedeDesligado || (c.Empresa!.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (c.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(c.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<FormaPagamento>().HasQueryFilter(f => FiltroDeRedeDesligado || (f.Empresa!.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (f.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(f.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<FornecedorErp>().HasQueryFilter(f => FiltroDeRedeDesligado || (f.Empresa!.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (f.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(f.Empresa!.ClienteFinalId.Value)))));
        modelBuilder.Entity<ParcelaNota>().HasQueryFilter(p => FiltroDeRedeDesligado || (p.NotaFiscal!.ClienteId == RedeDoFiltro
            && (CarteiraDesligada || (p.NotaFiscal!.Empresa!.ClienteFinalId != null && CarteiraDoFiltro.Contains(p.NotaFiscal!.Empresa!.ClienteFinalId.Value)))));
    }
}
