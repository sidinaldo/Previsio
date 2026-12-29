using Microsoft.EntityFrameworkCore;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;
using Previsio.Core.Contratos;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Notas;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.WhatsApp;

namespace Previsio.Aplicacao.Saude;

/// <summary>
/// Visão do admin sobre as integrações: os jobs agendados e, por rede, a caixa de e-mail,
/// o Bling de cada empresa e a fila de notas. Uma rede pede atenção quando tem aviso aberto.
/// </summary>
public class SaudeService
{
    // Ordem e nome dos jobs na tela; um job desconhecido aparece no fim com o próprio id
    private static readonly string[][] NomesJobs = new string[][]
    {
        new string[] { "leitura-email", "Leitura dos e-mails" },
        new string[] { "lancamento", "Lançamento no Bling" },
        new string[] { "avisos", "Avisos" },
        new string[] { "sincronizacao", "Sincronização das contas do Bling" },
        new string[] { "busca-xml-sefaz", "XML na SEFAZ (notas só em PDF)" },
        new string[] { "busca-completa-sefaz", "Busca completa na SEFAZ" },
        new string[] { "resumo-semanal", "Resumo por e-mail" },
        new string[] { "alerta-vencimentos", "Alerta de vencimentos (hoje e amanhã)" },
        new string[] { "alerta-whatsapp", "Alerta de vencimentos por WhatsApp" },
        new string[] { "avisos-teste", "Avisos do teste grátis" }
    };

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<Aviso> _registrosAviso;
    private readonly IRepositorio<NotaFiscal> _notas;
    private readonly IRepositorio<EnvioWhatsApp> _enviosWhatsApp;
    private readonly AvisosService _avisos;
    private readonly IAgendaJobs _agenda;
    private readonly TimeProvider _relogio;
    private readonly IRepositorio<CaixaPrevisio>? _caixaPrevisio;
    private readonly LeituraEmail.CaixaPrevisioConfiguracaoService? _configuracaoCaixa;

    // "caixaPrevisio" e "configuracaoCaixa" opcionais para os testes antigos (sem eles, a caixa fica desligada)
    public SaudeService(
        IRepositorio<Cliente> clientes,
        IRepositorio<Aviso> registrosAviso,
        IRepositorio<NotaFiscal> notas,
        IRepositorio<EnvioWhatsApp> enviosWhatsApp,
        AvisosService avisos,
        IAgendaJobs agenda,
        TimeProvider relogio,
        IRepositorio<CaixaPrevisio>? caixaPrevisio = null,
        LeituraEmail.CaixaPrevisioConfiguracaoService? configuracaoCaixa = null)
    {
        _caixaPrevisio = caixaPrevisio;
        _configuracaoCaixa = configuracaoCaixa;
        _clientes = clientes;
        _registrosAviso = registrosAviso;
        _notas = notas;
        _enviosWhatsApp = enviosWhatsApp;
        _avisos = avisos;
        _agenda = agenda;
        _relogio = relogio;
    }

    public async Task<SaudeDto> ObterAsync(CancellationToken cancelamento)
    {
        // Os avisos ficam em dia antes de decidir quem pede atenção
        await _avisos.AtualizarAsync(null, cancelamento);

        var saude = new SaudeDto();
        saude.GeradoEm = _relogio.GetUtcNow().UtcDateTime;
        saude.Jobs = Jobs();
        LeituraEmail.CaixaPrevisioOptions caixa = new LeituraEmail.CaixaPrevisioOptions();
        if (_configuracaoCaixa != null)
        {
            caixa = await _configuracaoCaixa.VigenteAsync(cancelamento);
        }
        saude.CaixaPrevisio = await CaixaPrevisioAsync(caixa, cancelamento);

        List<Cliente> clientes = await _clientes.ConsultarSomenteLeitura()
            .Include(c => c.ClientesFinais)
            .Include(c => c.Empresas)
            .Where(c => c.Ativo)
            .OrderBy(c => c.Nome)
            .ToListAsync(cancelamento);

        List<Aviso> avisos = await _registrosAviso.ConsultarSomenteLeitura()
            .Where(a => a.ResolvidoEm == null)
            .ToListAsync(cancelamento);

        // Contagem das notas por rede, empresa e situação, sem trazer as notas
        var contagens = await _notas.ConsultarSomenteLeitura()
            .GroupBy(n => new { n.ClienteId, n.EmpresaId, n.Status })
            .Select(g => new { g.Key.ClienteId, g.Key.EmpresaId, g.Key.Status, Quantidade = g.Count(), UltimaEm = g.Max(n => n.RecebidaEm) })
            .ToListAsync(cancelamento);

        // Envios de WhatsApp dos últimos dias, de todas as redes de uma vez
        DateTime hoje = PeriodoTeste.HojeBrasil(saude.GeradoEm);
        List<EnvioWhatsApp> enviosWhatsApp = await SituacaoWhatsAppRede
            .Recentes(_enviosWhatsApp.ConsultarSomenteLeitura(), hoje)
            .ToListAsync(cancelamento);

        foreach (Cliente cliente in clientes)
        {
            var rede = new SaudeRedeDto();
            rede.ClienteId = cliente.Id;
            rede.Nome = cliente.Nome;
            rede.Contrato = PeriodoTeste.Situacao(cliente, saude.GeradoEm);
            if (cliente.Contrato == SituacaoContrato.EmTeste && cliente.TesteTerminaEm.HasValue)
            {
                rede.DiasRestantesTeste = PeriodoTeste.DiasRestantes(cliente.TesteTerminaEm.Value, saude.GeradoEm);
            }
            rede.AvisosAbertos = avisos.Count(a => a.ClienteId == cliente.Id);
            rede.Atencao = rede.AvisosAbertos > 0;
            if (cliente.ImapHost.Trim() != "" && cliente.ImapUsuario.Trim() != "")
            {
                rede.Caixa = Caixa(cliente);
            }
            rede.EnderecoNotas = caixa.EnderecoDaRede(cliente.CodigoEncaminhamento);
            if (SituacaoWhatsAppRede.Ligado(cliente))
            {
                rede.WhatsApp = WhatsApp(enviosWhatsApp.Where(e => e.ClienteId == cliente.Id).ToList());
            }

            var daRede = contagens.Where(c => c.ClienteId == cliente.Id).ToList();
            rede.NotasAguardando = daRede.Where(c => c.Status == StatusNota.Recebida).Sum(c => c.Quantidade);
            rede.NotasComProblema = daRede.Where(c => StatusComProblema.Todos.Contains(c.Status)).Sum(c => c.Quantidade);
            if (daRede.Count > 0)
            {
                rede.UltimaNotaEm = daRede.Max(c => c.UltimaEm);
            }

            foreach (Empresa empresa in cliente.Empresas.Where(e => e.Ativo).OrderBy(e => e.Nome))
            {
                var item = new SaudeEmpresaDto();
                item.Id = empresa.Id;
                item.Nome = empresa.Nome;
                item.Cnpj = empresa.Cnpj;
                item.ErpConectado = empresa.ErpConectado;
                if (empresa.ErpConectado)
                {
                    item.TokenValidoAte = empresa.ErpTokenExpiraEm;
                }
                item.UltimaSincronizacaoEm = empresa.UltimaSincronizacaoEm;
                if (empresa.TemEmailProprio)
                {
                    item.Caixa = Caixa(empresa);
                }
                item.Sefaz = Sefaz(empresa, cliente.Empresas.ToList(), saude.GeradoEm);
                var daEmpresa = daRede.Where(c => c.EmpresaId == empresa.Id).ToList();
                item.NotasAguardando = daEmpresa.Where(c => c.Status == StatusNota.Recebida).Sum(c => c.Quantidade);
                item.NotasComProblema = daEmpresa.Where(c => StatusComProblema.Todos.Contains(c.Status)).Sum(c => c.Quantidade);
                item.AvisosAbertos = avisos.Count(a => a.EmpresaId == empresa.Id);
                rede.Empresas.Add(item);
            }
            saude.Redes.Add(rede);
        }

        // Quem pede atenção primeiro
        saude.Redes = saude.Redes.OrderByDescending(r => r.Atencao).ThenBy(r => r.Nome).ToList();
        saude.RedesComAtencao = saude.Redes.Count(r => r.Atencao);
        return saude;
    }

    private List<SaudeJobDto> Jobs()
    {
        List<ExecucaoAgendada> agendados = _agenda.Agendados();
        var lista = new List<SaudeJobDto>();
        foreach (string[] nome in NomesJobs)
        {
            ExecucaoAgendada? execucao = agendados.FirstOrDefault(a => a.Id == nome[0]);
            if (execucao != null)
            {
                lista.Add(Job(execucao, nome[1]));
            }
        }
        foreach (ExecucaoAgendada execucao in agendados)
        {
            bool conhecido = NomesJobs.Any(n => n[0] == execucao.Id);
            if (!conhecido)
            {
                lista.Add(Job(execucao, execucao.Id));
            }
        }
        return lista;
    }

    private static SaudeJobDto Job(ExecucaoAgendada execucao, string nome)
    {
        var job = new SaudeJobDto();
        job.Id = execucao.Id;
        job.Nome = nome;
        job.UltimaExecucaoEm = execucao.UltimaExecucaoEm;
        job.ProximaExecucaoEm = execucao.ProximaExecucaoEm;
        job.Situacao = Situacao(execucao);
        if (job.Situacao != "Ok" && job.Situacao != "Rodando")
        {
            job.Erro = execucao.Erro;
        }
        return job;
    }

    private static string Situacao(ExecucaoAgendada execucao)
    {
        string estado = execucao.UltimaSituacao ?? "";
        if (estado == "Succeeded")
        {
            return "Ok";
        }
        if (estado == "Failed")
        {
            return "Falhou";
        }
        if (estado == "Scheduled")
        {
            // Hangfire agenda uma nova tentativa depois de uma falha
            return "TentandoDeNovo";
        }
        if (estado == "Processing" || estado == "Enqueued")
        {
            return "Rodando";
        }
        if (!execucao.UltimaExecucaoEm.HasValue)
        {
            return "NuncaRodou";
        }
        // Estado que o Hangfire já apagou (expirou): a execução aconteceu e não ficou erro
        return "Ok";
    }

    private static SaudeWhatsAppDto WhatsApp(List<EnvioWhatsApp> envios)
    {
        var dto = new SaudeWhatsAppDto();
        SituacaoWhatsAppRede? situacao = SituacaoWhatsAppRede.Do(envios);
        if (situacao == null)
        {
            return dto;
        }
        dto.UltimoDia = situacao.UltimoDia;
        dto.Enviados = situacao.Enviados;
        dto.Falhas = situacao.Falhas;
        dto.Falhando = situacao.Falhando;
        if (situacao.Falhas > 0)
        {
            dto.UltimaFalhaEm = situacao.UltimaFalhaEm;
            dto.UltimoErro = situacao.UltimoErro;
        }
        return dto;
    }

    private async Task<SaudeCaixaPrevisioDto> CaixaPrevisioAsync(LeituraEmail.CaixaPrevisioOptions caixa, CancellationToken cancelamento)
    {
        var dto = new SaudeCaixaPrevisioDto();
        dto.Configurada = caixa.Configurada;
        dto.LeImap = caixa.LeImap;
        dto.RecebePeloWorker = caixa.RecebePeloWorker;
        dto.Endereco = caixa.Endereco.Trim();
        if (_caixaPrevisio == null)
        {
            return dto;
        }
        CaixaPrevisio? controle = await _caixaPrevisio.ConsultarSomenteLeitura()
            .FirstOrDefaultAsync(c => c.Id == CaixaPrevisio.IdUnico, cancelamento);
        if (controle == null)
        {
            return dto;
        }
        dto.UltimaLeituraEm = controle.UltimaConexaoEm;
        dto.UltimaEntradaEm = controle.UltimaEntradaEm;
        dto.UltimaFalhaEm = controle.UltimaFalhaConexaoEm;
        // A falha é da leitura IMAP; sem ela (só o Email Worker) não há conexão para falhar
        if (caixa.LeImap && controle.UltimaFalhaConexaoEm.HasValue)
        {
            if (!controle.UltimaConexaoEm.HasValue || controle.UltimaFalhaConexaoEm.Value > controle.UltimaConexaoEm.Value)
            {
                dto.Falhando = true;
                dto.UltimoErro = controle.UltimoErroConexao;
            }
        }
        dto.EmailsSemCodigo = controle.EmailsSemCodigo;
        dto.UltimoSemCodigoEm = controle.UltimoSemCodigoEm;
        dto.EmailsRedeParada = controle.EmailsRedeParada;
        dto.UltimoRedeParadaEm = controle.UltimoRedeParadaEm;
        return dto;
    }

    public static SaudeSefazDto Sefaz(Empresa empresa, List<Empresa> daRede, DateTime agoraUtc)
    {
        var dto = new SaudeSefazDto();
        dto.BuscaAtiva = empresa.SefazBuscaAtiva;
        Empresa? dono = BuscaSefaz.BuscaCompletaSefazService.DonoDoCertificado(empresa, daRede);
        if (dono != null)
        {
            if (dono.Id == empresa.Id)
            {
                dto.Certificado = "Proprio";
            }
            else
            {
                dto.Certificado = "Matriz";
            }
            dto.CertificadoDe = dono.Nome;
            dto.CertificadoValidoAte = dono.CertificadoValidoAte;
        }
        dto.Uf = empresa.Uf;
        if (string.IsNullOrWhiteSpace(dto.Uf) && dono != null)
        {
            dto.Uf = dono.Uf;
        }
        dto.Iniciada = empresa.SefazUltimoNsu != null;
        dto.UltimoNsu = empresa.SefazUltimoNsu;
        dto.UltimaBuscaEm = empresa.SefazUltimaBuscaEm;
        dto.ProximaBuscaEm = empresa.SefazProximaBuscaEm;
        dto.Situacao = empresa.SefazSituacao;
        BuscaSefaz.ProblemaSefazAtual? problema = BuscaSefaz.DiagnosticoSefaz.Problema(empresa, daRede, agoraUtc);
        if (problema != null)
        {
            dto.Problema = problema.Codigo;
            dto.ProblemaMensagem = problema.Mensagem;
            dto.Falhando = true;
        }
        return dto;
    }

    private static SaudeCaixaDto Caixa(ICaixaEmail caixa)
    {
        var dto = new SaudeCaixaDto();
        dto.Usuario = caixa.ImapUsuario;
        dto.UltimaLeituraEm = caixa.ImapUltimaConexaoEm;
        dto.UltimaFalhaEm = caixa.ImapUltimaFalhaConexaoEm;
        dto.UltimoErro = caixa.ImapUltimoErroConexao;
        if (caixa.ImapUltimaFalhaConexaoEm.HasValue)
        {
            if (!caixa.ImapUltimaConexaoEm.HasValue || caixa.ImapUltimaFalhaConexaoEm.Value > caixa.ImapUltimaConexaoEm.Value)
            {
                dto.Falhando = true;
            }
        }
        if (!dto.Falhando)
        {
            dto.UltimoErro = null;
        }
        return dto;
    }
}
