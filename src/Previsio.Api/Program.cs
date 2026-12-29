using Previsio.Aplicacao.Cobranca;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Aplicacao.BuscaSefaz;
using System.Text;
using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Previsio.Api.Autenticacao;
using Previsio.Api.Jobs;
using Previsio.Aplicacao.Abstracoes.Erp;
using Previsio.Bling;
using Previsio.Data;
using Previsio.Data.Repositorios;
using Previsio.Core.Abstracoes;
using Previsio.Core.Comum;
using Previsio.Core.Entidades;
using Previsio.Infra;
using Previsio.Infra.Configuracao;
using Previsio.Aplicacao.ConfiguracoesSaas;
using Previsio.Aplicacao.Categorias;
using Previsio.Aplicacao.FormasPagamento;
using Previsio.Aplicacao.Relatorios;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.EmailsIgnorados;
using Previsio.Aplicacao.Sincronizacao;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao;

var builder = WebApplication.CreateBuilder(args);

// Última camada da configuração: o que o admin salvou em "Configurações do SaaS" (Smtp, Asaas, Cobranca,
// WhatsApp). Vale mais que o appsettings e as variáveis de ambiente; é preenchida ao subir e a cada gravação.
var sobreposicaoSaas = new SobreposicaoConfiguracaoSaas();
((IConfigurationBuilder)builder.Configuration).Add(sobreposicaoSaas);
builder.Services.AddSingleton<ISobreposicaoConfiguracao>(sobreposicaoSaas);

string conexao = builder.Configuration.GetConnectionString("Previsio")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Previsio no appsettings.");

// Banco
// Filtro global por rede (HasQueryFilter): o escopo de cada requisição vem do usuário do token
// (admin vê todas; usuário de rede, só a dele); job e rota sem login não veem nada até declarar o escopo
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IEscopoDados>(servicos =>
{
    IHttpContextAccessor requisicao = servicos.GetRequiredService<IHttpContextAccessor>();
    return new EscopoDados(() => requisicao.HttpContext?.User);
});
builder.Services.AddDbContext<PrevisioDbContext>(opcoes => opcoes.UseNpgsql(conexao));
builder.Services.AddScoped(typeof(IRepositorio<>), typeof(Repositorio<>));

// Criptografia de tokens e senhas. As chaves ficam numa pasta fixa:
// se ela for apagada, os tokens gravados não poderão mais ser lidos.
string pastaChaves = builder.Configuration["DataProtection:PastaChaves"] ?? "chaves-dataprotection";
builder.Services.AddDataProtection()
    .SetApplicationName("Previsio")
    .PersistKeysToFileSystem(new DirectoryInfo(pastaChaves));

// Bling
builder.Services.Configure<BlingOptions>(builder.Configuration.GetSection(BlingOptions.Secao));
builder.Services.AddSingleton<LimitadorRequisicoes>();
builder.Services.AddHttpClient<BlingClient>(cliente =>
{
    cliente.Timeout = TimeSpan.FromSeconds(60);
});
// O ERP que os serviços enxergam (Previsio.Aplicacao.Abstracoes.Erp): hoje, o Bling
builder.Services.AddScoped<IErp, ErpBling>();

// Implementações técnicas (IMAP, SMTP, SEFAZ, Hangfire, criptografia): Previsio.Infra
builder.Services.AddPrevisioInfra(builder.Configuration);

// Serviços de aplicação (um por assunto): Previsio.Aplicacao
builder.Services.AddPrevisioAplicacao();
builder.Services.Configure<SincronizacaoOptions>(builder.Configuration.GetSection(SincronizacaoOptions.Secao));
builder.Services.Configure<CategoriasOptions>(builder.Configuration.GetSection(CategoriasOptions.Secao));
builder.Services.Configure<FormasPagamentoOptions>(builder.Configuration.GetSection(FormasPagamentoOptions.Secao));
builder.Services.Configure<RelatoriosOptions>(builder.Configuration.GetSection(RelatoriosOptions.Secao));
builder.Services.Configure<BuscaSefazOptions>(builder.Configuration.GetSection(BuscaSefazOptions.Secao));
builder.Services.Configure<AlertaVencimentosOptions>(builder.Configuration.GetSection(AlertaVencimentosOptions.Secao));
builder.Services.Configure<LeituraEmailOptions>(builder.Configuration.GetSection(LeituraEmailOptions.Secao));
builder.Services.Configure<CobrancaOptions>(builder.Configuration.GetSection(CobrancaOptions.Secao));
// Caixa única do Previsio para o encaminhamento das notas: vale a seção "Entrada de notas" das Configurações do SaaS (tabela
// configuracoes_saas, chaves CaixaPrevisio:*); CaixaPrevisio__* só vale enquanto a tela nunca foi salva (vazia = desligada)
builder.Services.Configure<Previsio.Aplicacao.LeituraEmail.CaixaPrevisioOptions>(
    builder.Configuration.GetSection(Previsio.Aplicacao.LeituraEmail.CaixaPrevisioOptions.Secao));
builder.Services.AddSingleton(new AmbienteAplicacao(builder.Environment.IsDevelopment()));
builder.Services.AddSingleton(TimeProvider.System);

// Jobs em segundo plano (Hangfire) e a fila que os serviços usam para pedir um job
builder.Services.AddScoped<IFilaJobs, FilaJobsHangfire>();
builder.Services.AddScoped<LeituraEmailJob>();
builder.Services.AddScoped<LancamentoNotaJob>();
builder.Services.AddScoped<SincronizacaoContasJob>();
builder.Services.AddScoped<BuscaXmlSefazJob>();
builder.Services.AddScoped<BuscaCompletaSefazJob>();
builder.Services.AddScoped<AvisosJob>();
builder.Services.AddScoped<ResumoSemanalJob>();
builder.Services.AddScoped<AvisosTesteJob>();
builder.Services.AddScoped<AlertaVencimentosJob>();
builder.Services.AddScoped<AlertaWhatsAppJob>();
builder.Services.AddScoped<CobrancaJob>();

// Autenticação: token JWT no header "Authorization: Bearer {token}"
IConfigurationSection secaoJwt = builder.Configuration.GetSection(JwtOptions.Secao);
JwtOptions opcoesJwt = secaoJwt.Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(opcoesJwt.Chave) < JwtOptions.TamanhoMinimoChave)
{
    throw new InvalidOperationException(
        "Configure Jwt:Chave com pelo menos " + JwtOptions.TamanhoMinimoChave + " caracteres, fora do Git.");
}
if (opcoesJwt.ValidadeMinutos <= 0)
{
    throw new InvalidOperationException("Jwt:ValidadeMinutos precisa ser maior que zero.");
}

builder.Services.Configure<JwtOptions>(secaoJwt);
builder.Services.AddSingleton<GeradorTokenJwt>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opcoes =>
    {
        // Mantém os nomes curtos das claims ("sub", "role", "cliente_id")
        opcoes.MapInboundClaims = false;
        opcoes.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = opcoesJwt.Emissor,
            ValidateAudience = true,
            ValidAudience = opcoesJwt.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = GeradorTokenJwt.CriarChave(opcoesJwt.Chave),
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimsPrevisio.Nome,
            RoleClaimType = ClaimsPrevisio.Perfil
        };
        opcoes.Events = new JwtBearerEvents
        {
            OnTokenValidated = ValidacaoTokenUsuario.ValidarAsync
        };
    });

builder.Services.AddAuthorization(opcoes =>
{
    // Toda rota exige login, a não ser que esteja marcada com [AllowAnonymous]
    opcoes.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

int tentativasLogin = builder.Configuration.GetValue<int>(
    LimitesRequisicao.ChaveTentativasLogin, LimitesRequisicao.TentativasLoginPadrao);
if (tentativasLogin <= 0)
{
    throw new InvalidOperationException(LimitesRequisicao.ChaveTentativasLogin + " precisa ser maior que zero.");
}

// Atrás do Cloudflare Tunnel o IP real vem num cabeçalho (ver IpDoCliente)
string? cabecalhoIpReal = builder.Configuration[IpDoCliente.ChaveCabecalhoIpReal];

builder.Services.AddRateLimiter(opcoes =>
{
    opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opcoes.AddPolicy(LimitesRequisicao.Login, contexto =>
    {
        string ip = IpDoCliente.Obter(contexto, cabecalhoIpReal);

        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = tentativasLogin,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

// Jobs em segundo plano
builder.Services.AddHangfire(configuracao => configuracao
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(opcoes => opcoes.UseNpgsqlConnection(conexao)));
builder.Services.AddHangfireServer(opcoes =>
{
    opcoes.WorkerCount = 2;
});

// Painel Angular
string urlFront = builder.Configuration["Front:Url"] ?? "http://localhost:4200";
Uri? enderecoFront;
if (!Uri.TryCreate(urlFront, UriKind.Absolute, out enderecoFront))
{
    throw new InvalidOperationException("Front:Url precisa ser uma URL completa, como http://localhost:4200/#.");
}
// O navegador envia só a origem (esquema, host e porta): o "/#" das rotas do painel fica de fora
string origemFront = enderecoFront.GetLeftPart(UriPartial.Authority);
builder.Services.AddCors(opcoes =>
{
    opcoes.AddPolicy("front", politica => politica
        .WithOrigins(origemFront)
        .AllowAnyHeader()
        .AllowAnyMethod()
        // Nome do arquivo das exportações (o front usa para salvar)
        .WithExposedHeaders("Content-Disposition"));
});

// Usuário de cliente final de BPO: só as rotas de consulta marcadas com [PermiteClienteFinal]
builder.Services.AddControllers(opcoes =>
{
    opcoes.Filters.Add(new BloqueioClienteFinalFiltro());
    opcoes.Filters.Add(new BloqueioCarteiraFiltro());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opcoes =>
{
    // Botão "Authorize" do Swagger: cole o token retornado por POST /api/auth/login
    var esquema = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Token retornado por POST /api/auth/login"
    };
    opcoes.AddSecurityDefinition("Bearer", esquema);

    var referencia = new OpenApiSecurityScheme
    {
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    var requisito = new OpenApiSecurityRequirement();
    requisito.Add(referencia, new List<string>());
    opcoes.AddSecurityRequirement(requisito);
});

var app = builder.Build();

// Aplica as migrations ao subir (prático no piloto)
using (IServiceScope escopo = app.Services.CreateScope())
{
    PrevisioDbContext db = escopo.ServiceProvider.GetRequiredService<PrevisioDbContext>();
    db.Database.Migrate();

    // Sem usuário na subida: o admin inicial é procurado em modo sistema
    using IDisposable sistema = escopo.ServiceProvider.GetRequiredService<IEscopoDados>().UsarSistema();

    // Primeiro administrador, a partir da seção AdminInicial (só se ainda não houver nenhum)
    await AdminInicial.GarantirAsync(
        escopo.ServiceProvider.GetRequiredService<IRepositorio<Usuario>>(),
        escopo.ServiceProvider.GetRequiredService<AutenticacaoService>(),
        app.Configuration,
        app.Logger,
        CancellationToken.None);

    // Configurações do SaaS gravadas pela tela passam a valer por cima do appsettings
    try
    {
        await escopo.ServiceProvider.GetRequiredService<ConfiguracoesSaasService>().RecarregarAsync(CancellationToken.None);
    }
    catch (Exception erro)
    {
        app.Logger.LogError(erro, "Não foi possível carregar as Configurações do SaaS; valem o appsettings e as variáveis de ambiente");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("front");

// Por padrão o painel do Hangfire só abre a partir da própria máquina.
// Fica antes da autenticação porque o navegador não envia o token JWT.
app.UseHangfireDashboard("/hangfire");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Para o deploy e o monitoramento: a API está de pé e fala com o banco. Sem login e fora de /api,
// então o nginx não expõe (só é alcançável pela rede interna dos contêineres).
app.MapGet("/health", async (PrevisioDbContext banco, CancellationToken cancelamento) =>
{
    bool conectado = await banco.Database.CanConnectAsync(cancelamento);
    if (conectado)
    {
        return Results.Ok("ok");
    }
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

// Agenda dos jobs
IRecurringJobManager agenda = app.Services.GetRequiredService<IRecurringJobManager>();
var opcoesAgenda = new RecurringJobOptions { TimeZone = RelogioBrasil.Fuso };
SincronizacaoOptions opcoesSincronizacao = app.Configuration.GetSection(SincronizacaoOptions.Secao).Get<SincronizacaoOptions>()
    ?? new SincronizacaoOptions();

agenda.AddOrUpdate<LeituraEmailJob>(
    "leitura-email", j => j.ExecutarAsync(CancellationToken.None), "*/10 * * * *", opcoesAgenda);
agenda.AddOrUpdate<LancamentoNotaJob>(
    "lancamento", j => j.LancarPendentesAsync(CancellationToken.None), "*/10 * * * *", opcoesAgenda);
// 5 minutos depois da leitura e do lançamento: avisos do que precisa de alguém e o e-mail dos novos
agenda.AddOrUpdate<AvisosJob>(
    "avisos", j => j.ExecutarAsync(CancellationToken.None), "5-59/10 * * * *", opcoesAgenda);
agenda.AddOrUpdate<SincronizacaoContasJob>(
    "sincronizacao", j => j.ExecutarAsync(CancellationToken.None), opcoesSincronizacao.Cron(), opcoesAgenda);
// De 5 em 5 minutos: o XML das notas que chegaram só em PDF, na SEFAZ
agenda.AddOrUpdate<BuscaXmlSefazJob>(
    "busca-xml-sefaz", j => j.ExecutarAsync(CancellationToken.None), "2-59/5 * * * *", opcoesAgenda);
// De 15 em 15 minutos: busca completa na SEFAZ (cada empresa respeita o próprio intervalo, mínimo 1 hora)
agenda.AddOrUpdate<BuscaCompletaSefazJob>(
    "busca-completa-sefaz", j => j.ExecutarAsync(CancellationToken.None), "9-59/15 * * * *", opcoesAgenda);
// De hora em hora: e-mails do fim do teste grátis (3 dias antes e quando acaba)
agenda.AddOrUpdate<AvisosTesteJob>(
    "avisos-teste", j => j.ExecutarAsync(CancellationToken.None), "12 * * * *", opcoesAgenda);
// De hora em hora: e-mail das contas que vencem hoje e amanhã, na hora escolhida por cada rede
agenda.AddOrUpdate<AlertaVencimentosJob>(
    "alerta-vencimentos", j => j.ExecutarAsync(CancellationToken.None), "7 * * * *", opcoesAgenda);
// De hora em hora: alerta de vencimentos por WhatsApp, só na hora escolhida por cada rede (job à parte
// do e-mail: falha no provedor do WhatsApp não atrasa o e-mail nem a sincronização)
agenda.AddOrUpdate<AlertaWhatsAppJob>(
    "alerta-whatsapp", j => j.ExecutarAsync(CancellationToken.None), "9 * * * *", opcoesAgenda);
// De hora em hora: o resumo semanal das redes cujo dia e hora chegaram (cada rede escolhe os seus)
agenda.AddOrUpdate<ResumoSemanalJob>(
    "resumo-semanal", j => j.ExecutarAsync(CancellationToken.None), "2 * * * *", opcoesAgenda);
// De hora em hora: bloqueia a rede inadimplente além da tolerância (ou cancelada com o mês pago encerrado)
// e desbloqueia a que voltou a ficar em dia; o webhook já faz isso na hora, o job pega a virada do prazo
agenda.AddOrUpdate<CobrancaJob>(
    "cobranca", j => j.ExecutarAsync(CancellationToken.None), "17 * * * *", opcoesAgenda);

app.Run();
