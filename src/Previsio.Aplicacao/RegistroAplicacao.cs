using Previsio.Aplicacao.BuscaSefaz;
using Microsoft.Extensions.DependencyInjection;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Bling;
using Previsio.Aplicacao.Certificados;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Conferencia;
using Previsio.Aplicacao.Contas;
using Previsio.Aplicacao.Contratos;
using Previsio.Aplicacao.Email;
using Previsio.Aplicacao.EmailsIgnorados;
using Previsio.Aplicacao.Empresas;
using Previsio.Aplicacao.Exportacao;
using Previsio.Aplicacao.Falhas;
using Previsio.Aplicacao.LeituraEmail;
using Previsio.Aplicacao.Notas;
using Previsio.Aplicacao.NotasSoPdf;
using Previsio.Aplicacao.Painel;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.Saude;
using Previsio.Aplicacao.Sincronizacao;
using Previsio.Aplicacao.Usuarios;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Core.NFe;
using Previsio.Core.Painel;

using Previsio.Aplicacao.Categorias;
using Previsio.Aplicacao.FormasPagamento;
using Previsio.Aplicacao.Relatorios;
using Previsio.Aplicacao.WhatsApp;

namespace Previsio.Aplicacao;

/// <summary>
/// Registra os serviços de aplicação na injeção de dependência. As interfaces de Abstracoes são
/// registradas pela Infra (AddPrevisioInfra) e pela API (fila de jobs); os repositórios, pelo Program.
/// </summary>
public static class RegistroAplicacao
{
    public static IServiceCollection AddPrevisioAplicacao(this IServiceCollection servicos)
    {
        // Leitura da NF-e e cálculo do painel (Core)
        servicos.AddSingleton<LeitorNFe>();
        servicos.AddSingleton<CalculadoraPainel>();

        // Clientes, empresas, usuários e acesso
        // Jobs: uma rede por vez, cada uma no escopo do filtro global
        servicos.AddScoped<Comum.ExecutorPorRede>();
        servicos.AddScoped<LeituraEmail.CaixaPrevisioService>();
        // Servidor da caixa do Previsio: tela do admin, ou CaixaPrevisio:* enquanto a tela nunca foi salva
        servicos.AddScoped<LeituraEmail.CaixaPrevisioConfiguracaoService>();
        // E-mail de saída, Asaas, cobrança e WhatsApp: tela do admin, ou o appsettings enquanto a seção nunca foi salva
        servicos.AddScoped<ConfiguracoesSaas.ConfiguracoesSaasService>();
        servicos.AddScoped<ClientesService>();
        // Planos, assinatura no gateway, faturas e bloqueio por cobrança
        servicos.AddScoped<Cobranca.PlanosService>();
        servicos.AddScoped<Cobranca.CobrancaService>();
        servicos.AddScoped<Cobranca.ResumoCobrancaRede>();
        servicos.AddScoped<EmpresasService>();
        servicos.AddScoped<AcessoEmpresaService>();
        servicos.AddScoped<Bpo.EscopoClienteFinalService>();
        servicos.AddScoped<Bpo.ClientesFinaisService>();
        servicos.AddScoped<Bpo.AlertasClienteFinalService>();
        servicos.AddScoped<Fila.FilaService>();
        servicos.AddScoped<Fila.ConfiguracaoFilaService>();
        servicos.AddScoped<Relatorios.RelatoriosFinanceirosService>();
        servicos.AddScoped<UsuariosService>();
        servicos.AddScoped<AutenticacaoService>();
        servicos.AddScoped<RedefinicaoSenhaService>();

        // Bling
        servicos.AddScoped<TokenBlingService>();
        servicos.AddScoped<BlingConexaoService>();
        servicos.AddScoped<ConferenciaBlingService>();
        servicos.AddScoped<ConfiguracaoConferenciaService>();
        servicos.AddScoped<FornecedoresBlingService>();
        servicos.AddScoped<ContasAntigasEmAberto>();
        servicos.AddScoped<SincronizacaoContasService>();
        servicos.AddScoped<ContasReceberBlingService>();
        servicos.AddScoped<SincronizacaoManualService>();
        servicos.AddScoped<CategoriasBlingService>();
        servicos.AddScoped<CategoriaLancamentoService>();
        servicos.AddScoped<CategoriasService>();
        servicos.AddScoped<FormasPagamentoBlingService>();
        servicos.AddScoped<FormaPagamentoLancamentoService>();
        servicos.AddScoped<FormasPagamentoService>();
        servicos.AddScoped<DossieService>();
        servicos.AddScoped<ContasReceberService>();
        servicos.AddScoped<FluxoCaixaService>();

        // Leitura das caixas de e-mail
        servicos.AddScoped<LeituraEmailService>();

        // Notas e falhas
        servicos.AddScoped<RegistroNotaService>();
        servicos.AddScoped<NotasService>();
        servicos.AddScoped<LancamentoNotaService>();
        servicos.AddScoped<FalhasService>();

        // Notas só em PDF e certificado A1
        servicos.AddScoped<RegistroNotaSoPdf>();
        servicos.AddScoped<NotasSoPdfService>();
        servicos.AddScoped<BuscaXmlSefazService>();
        servicos.AddScoped<BuscaCompletaSefazService>();
        servicos.AddScoped<CertificadosService>();
        servicos.AddScoped<EmailsIgnoradosService>();

        // Painel, contas a pagar e exportação
        servicos.AddScoped<PainelService>();
        servicos.AddScoped<ContasPagarService>();
        servicos.AddScoped<ExportacaoService>();

        // Avisos, e-mails e contrato
        servicos.AddScoped<AvisosService>();
        servicos.AddScoped<ResumoSemanalService>();
        servicos.AddScoped<AlertaVencimentosService>();
        servicos.AddScoped<AlertaWhatsAppService>();
        servicos.AddScoped<EnvioWhatsAppService>();
        servicos.AddScoped<MeuWhatsAppService>();
        servicos.AddScoped<TesteEmailService>();
        servicos.AddScoped<ContratosService>();
        servicos.AddScoped<AvisosTesteService>();
        servicos.AddScoped<SaudeService>();

        return servicos;
    }
}
