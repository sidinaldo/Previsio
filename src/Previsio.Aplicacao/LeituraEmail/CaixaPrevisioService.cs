using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Core.Abstracoes;
using Previsio.Core.Contratos;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.LeituraEmail;

/// <summary>
/// Caixa única do Previsio (seção "Entrada de notas" das Configurações do SaaS, ou CaixaPrevisio:* enquanto a tela nunca foi salva),
/// para onde os clientes encaminham as notas. Os e-mails chegam pela leitura IMAP da caixa (LerAsync) ou
/// entregues pelo Email Worker do Cloudflare na API (ReceberAsync), e seguem o mesmo caminho:
/// - cada e-mail vai para a rede do código no endereço (notas+código@...), lido no destinatário do envelope
///   (Worker) ou nos cabeçalhos de entrega (IMAP);
/// - sem código válido, ou com o código de uma rede que não está sendo processada, não vira nota e só
///   entra na contagem da tela Saúde (nunca adivinha a rede);
/// - o e-mail é processado no escopo da rede, pelo mesmo caminho das caixas legadas (dedup pela chave).
/// Nenhuma senha, servidor ou porta do cliente é usada.
/// </summary>
public class CaixaPrevisioService
{
    public const int TentativasPorEmail = 3;
    private const int TamanhoMaximoErro = 500;

    public const string ResultadoLido = "lido";
    public const string ResultadoSemCodigo = "sem-codigo";
    public const string ResultadoRedeParada = "rede-parada";
    // A caixa está desligada (sem endereço ou sem caminho de entrada): o e-mail entregue não foi lido
    public const string ResultadoDesligada = "desligada";

    private readonly ILeitorImap _imap;
    private readonly CaixaPrevisioConfiguracaoService _configuracao;
    // Servidor em vigor, carregado no início de cada leitura
    private CaixaPrevisioOptions _opcoes = new CaixaPrevisioOptions();
    private readonly IRepositorio<CaixaPrevisio> _caixas;
    private readonly IRepositorio<Cliente> _clientes;
    private readonly IEscopoDados _escopo;
    private readonly ExecutorPorRede _redes;
    private readonly TimeProvider _relogio;
    private readonly ILogger<CaixaPrevisioService> _logger;

    public CaixaPrevisioService(
        ILeitorImap imap,
        CaixaPrevisioConfiguracaoService configuracao,
        IRepositorio<CaixaPrevisio> caixas,
        IRepositorio<Cliente> clientes,
        IEscopoDados escopo,
        ExecutorPorRede redes,
        TimeProvider relogio,
        ILogger<CaixaPrevisioService> logger)
    {
        _imap = imap;
        _configuracao = configuracao;
        _caixas = caixas;
        _clientes = clientes;
        _escopo = escopo;
        _redes = redes;
        _relogio = relogio;
        _logger = logger;
    }

    public async Task LerAsync(CancellationToken cancelamento)
    {
        _opcoes = await _configuracao.VigenteAsync(cancelamento);
        if (!_opcoes.LeImap)
        {
            return;
        }
        // A caixa é de todas as redes: o controle e a descoberta da rede de cada e-mail são de sistema;
        // a leitura de cada e-mail roda no escopo da rede dele
        using (_escopo.UsarSistema())
        {
            await LerNoSistemaAsync(cancelamento);
        }
    }

    private async Task LerNoSistemaAsync(CancellationToken cancelamento)
    {
        CaixaPrevisio controle = await ControleAsync(cancelamento);
        using ISessaoImap sessao = _imap.NovaSessao();
        List<long> encontrados;
        string passo = "abrir a senha da caixa do Previsio gravada no Previsio";
        try
        {
            string senha = await _configuracao.SenhaAsync(cancelamento);
            passo = "conectar ao servidor da caixa do Previsio";
            await sessao.ConectarAsync(_opcoes.Host.Trim(), _opcoes.Porta, _opcoes.Ssl, cancelamento);
            passo = "entrar na caixa do Previsio (usuário ou senha)";
            await sessao.EntrarAsync(_opcoes.Usuario.Trim(), senha, cancelamento);
            passo = "abrir a caixa de entrada";
            await sessao.AbrirCaixaDeEntradaAsync(cancelamento);
            controle.UltimaConexaoEm = Agora();
            await _caixas.SalvarAsync(cancelamento);

            passo = "procurar e-mails novos";
            long validade = sessao.ValidadeUids;
            if (ControleUidEmail.PrecisaRecomecar(controle.UidValidity, controle.UltimoUid, validade))
            {
                controle.UidValidity = validade;
                controle.UltimoUid = null;
                await _caixas.SalvarAsync(cancelamento);
                DateTime desde = Agora().Date.AddDays(-ControleUidEmail.DiasPrimeiraLeitura);
                encontrados = await sessao.ProcurarRecebidosDesdeAsync(desde, cancelamento);
                long? proximo = sessao.ProximoUid;
                if (encontrados.Count == 0 && proximo.HasValue)
                {
                    controle.UltimoUid = proximo.Value - 1;
                    await _caixas.SalvarAsync(cancelamento);
                }
            }
            else
            {
                encontrados = await sessao.ProcurarDepoisDoUidAsync(controle.UltimoUid!.Value, cancelamento);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception erro)
        {
            controle.UltimaFalhaConexaoEm = Agora();
            controle.UltimoErroConexao = Limitar("Falha ao " + passo + ": " + erro.Message);
            await _caixas.SalvarAsync(cancelamento);
            _logger.LogError(erro, "Caixa do Previsio: falha ao {Passo}", passo);
            return;
        }

        List<long> paraLer = ControleUidEmail.ProximosParaLer(encontrados, controle.UltimoUid, LeituraEmailService.MaximoMensagensPorExecucao);
        int lidos = 0;
        int semCodigo = 0;
        int redeParada = 0;
        foreach (long uid in paraLer)
        {
            try
            {
                EmailRecebido email = await sessao.ObterAsync(uid, cancelamento);
                string resultado = await EncaminharAsync(email, controle, cancelamento);
                if (resultado == ResultadoSemCodigo)
                {
                    semCodigo++;
                }
                else if (resultado == ResultadoRedeParada)
                {
                    redeParada++;
                }
                else
                {
                    lidos++;
                }
                controle.UltimoUid = uid;
                controle.UidComFalha = null;
                controle.TentativasUidComFalha = 0;
                await _caixas.SalvarAsync(cancelamento);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception erro)
            {
                _logger.LogError(erro, "Caixa do Previsio: erro ao ler o e-mail {Uid}", uid);
                if (!sessao.Conectado)
                {
                    break;
                }
                bool pular = RegistrarFalha(controle, uid);
                await _caixas.SalvarAsync(cancelamento);
                if (!pular)
                {
                    // Tenta o mesmo e-mail na próxima execução
                    break;
                }
            }
        }

        if (sessao.Conectado)
        {
            await sessao.DesconectarAsync(cancelamento);
        }
        _logger.LogInformation(
            "Caixa do Previsio: {Lidos} e-mails das redes, {SemCodigo} sem código, {Parada} de rede parada",
            lidos, semCodigo, redeParada);
    }

    /// <summary>
    /// E-mail entregue pelo Email Worker (o token já foi conferido): vai para a rede do código no
    /// destinatário do envelope (notas+código@..., o endereço que o Cloudflare recebeu), que vale antes dos
    /// cabeçalhos do e-mail. Devolve ResultadoLido, ResultadoSemCodigo, ResultadoRedeParada ou
    /// ResultadoDesligada. Uma exceção sobe: o Worker guarda o e-mail na caixa reserva ou o remetente tenta
    /// de novo, e a chave da nota evita duplicar.
    /// </summary>
    public async Task<string> ReceberAsync(EmailRecebido email, string? destinatario, CancellationToken cancelamento)
    {
        _opcoes = await _configuracao.VigenteAsync(cancelamento);
        if (!_opcoes.Configurada)
        {
            return ResultadoDesligada;
        }
        string envelope = (destinatario ?? "").Trim().Trim('<', '>').Trim();
        if (envelope.Contains('@'))
        {
            email.Destinatarios.RemoveAll(d => string.Equals(d, envelope, StringComparison.OrdinalIgnoreCase));
            email.Destinatarios.Insert(0, envelope);
        }
        using (_escopo.UsarSistema())
        {
            CaixaPrevisio controle = await ControleAsync(cancelamento);
            string resultado = await EncaminharAsync(email, controle, cancelamento);
            controle.UltimaEntradaEm = Agora();
            await _caixas.SalvarAsync(cancelamento);
            _logger.LogInformation("Caixa do Previsio: e-mail entregue pelo Email Worker ({Resultado})", resultado);
            return resultado;
        }
    }

    private async Task<string> EncaminharAsync(EmailRecebido email, CaixaPrevisio controle, CancellationToken cancelamento)
    {
        string? codigo = CodigoDoEmail(email);
        RedeDoCodigo? rede = null;
        if (codigo != null)
        {
            rede = await _clientes.ConsultarSomenteLeitura()
                .Where(c => c.CodigoEncaminhamento == codigo)
                .Select(c => new RedeDoCodigo { Id = c.Id })
                .FirstOrDefaultAsync(cancelamento);
        }
        if (rede == null)
        {
            controle.EmailsSemCodigo++;
            controle.UltimoSemCodigoEm = Agora();
            return ResultadoSemCodigo;
        }

        int redeId = rede.Id;
        bool processa = await _clientes.ConsultarSomenteLeitura()
            .Where(PeriodoTeste.Processa(Agora()))
            .AnyAsync(c => c.Id == redeId, cancelamento);
        if (!processa)
        {
            controle.EmailsRedeParada++;
            controle.UltimoRedeParadaEm = Agora();
            return ResultadoRedeParada;
        }

        string endereco = _opcoes.EnderecoDaRede(codigo) ?? "";
        await _redes.NaRedeAsync<LeituraEmailService>(redeId,
            (servico, c) => servico.ProcessarEncaminhadoAsync(redeId, email, endereco, c), cancelamento);
        return ResultadoLido;
    }

    /// <summary>O código da rede no primeiro destinatário que é da caixa do Previsio.</summary>
    public string? CodigoDoEmail(EmailRecebido email)
    {
        foreach (string destinatario in email.Destinatarios)
        {
            string? codigo = _opcoes.CodigoDoEndereco(destinatario);
            if (codigo != null)
            {
                return codigo;
            }
        }
        return null;
    }

    // Conta a falha do e-mail; na 3ª do mesmo e-mail, pula ele para não travar os seguintes
    private bool RegistrarFalha(CaixaPrevisio controle, long uid)
    {
        if (controle.UidComFalha == uid)
        {
            controle.TentativasUidComFalha++;
        }
        else
        {
            controle.UidComFalha = uid;
            controle.TentativasUidComFalha = 1;
        }
        if (controle.TentativasUidComFalha < TentativasPorEmail)
        {
            return false;
        }
        _logger.LogError("Caixa do Previsio: e-mail {Uid} pulado depois de {Tentativas} falhas", uid, controle.TentativasUidComFalha);
        controle.UltimoUid = uid;
        controle.UidComFalha = null;
        controle.TentativasUidComFalha = 0;
        return true;
    }

    private async Task<CaixaPrevisio> ControleAsync(CancellationToken cancelamento)
    {
        CaixaPrevisio? controle = await _caixas.Consultar().FirstOrDefaultAsync(c => c.Id == CaixaPrevisio.IdUnico, cancelamento);
        if (controle == null)
        {
            controle = new CaixaPrevisio();
            _caixas.Adicionar(controle);
            await _caixas.SalvarAsync(cancelamento);
        }
        return controle;
    }

    private DateTime Agora()
    {
        return _relogio.GetUtcNow().UtcDateTime;
    }

    private static string Limitar(string texto)
    {
        if (texto.Length <= TamanhoMaximoErro)
        {
            return texto;
        }
        return texto.Substring(0, TamanhoMaximoErro);
    }
}
