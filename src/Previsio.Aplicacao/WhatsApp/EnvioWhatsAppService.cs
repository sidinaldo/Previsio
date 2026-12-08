using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.WhatsApp;

/// <summary>
/// Envia uma mensagem de WhatsApp e registra o resultado em envios_whatsapp: no máximo uma por
/// usuário, tipo e dia. Falha do provedor fica registrada (e no log) e não sobe: o e-mail e a
/// sincronização seguem. Depois de 3 tentativas com falha no mesmo dia, desiste até o dia seguinte.
/// </summary>
public class EnvioWhatsAppService
{
    public const int TamanhoMaximoErro = 500;

    private readonly IRepositorio<EnvioWhatsApp> _envios;
    private readonly IEnvioWhatsApp _whatsapp;
    private readonly TimeProvider _relogio;
    private readonly ILogger<EnvioWhatsAppService> _logger;

    public EnvioWhatsAppService(
        IRepositorio<EnvioWhatsApp> envios,
        IEnvioWhatsApp whatsapp,
        TimeProvider relogio,
        ILogger<EnvioWhatsAppService> logger)
    {
        _envios = envios;
        _whatsapp = whatsapp;
        _relogio = relogio;
        _logger = logger;
    }

    /// <summary>
    /// "{nome}" no texto vira o nome do usuário. Devolve true quando a mensagem saiu agora.
    /// </summary>
    public async Task<bool> EnviarAsync(
        int clienteId, Usuario usuario, TipoEnvioWhatsApp tipo, DateTime dia, string texto, CancellationToken cancelamento)
    {
        if (string.IsNullOrWhiteSpace(usuario.WhatsAppTelefone) || !usuario.WhatsAppOptIn)
        {
            return false;
        }
        DateTime data = dia.Date;
        EnvioWhatsApp? registro = await _envios.Consultar()
            .FirstOrDefaultAsync(e => e.UsuarioId == usuario.Id && e.Tipo == tipo && e.Dia == data, cancelamento);
        if (registro != null)
        {
            if (registro.Situacao == SituacaoEnvioWhatsApp.Enviado)
            {
                return false;
            }
            if (registro.Tentativas >= EnvioWhatsApp.MaximoTentativasPorDia)
            {
                return false;
            }
        }
        else
        {
            registro = new EnvioWhatsApp();
            registro.ClienteId = clienteId;
            registro.UsuarioId = usuario.Id;
            registro.Tipo = tipo;
            registro.Dia = data;
            _envios.Adicionar(registro);
        }

        registro.Tentativas = registro.Tentativas + 1;
        registro.UltimaTentativaEm = _relogio.GetUtcNow().UtcDateTime;
        try
        {
            await _whatsapp.EnviarTextoAsync(usuario.WhatsAppTelefone, texto.Replace("{nome}", usuario.Nome), cancelamento);
            registro.Situacao = SituacaoEnvioWhatsApp.Enviado;
            registro.Erro = null;
        }
        catch (OperationCanceledException erro)
        {
            if (cancelamento.IsCancellationRequested)
            {
                throw;
            }
            // Tempo esgotado do provedor: falha comum
            RegistrarFalha(registro, erro, clienteId, usuario.Id, tipo);
        }
        catch (Exception erro)
        {
            RegistrarFalha(registro, erro, clienteId, usuario.Id, tipo);
        }
        await _envios.SalvarAsync(cancelamento);
        return registro.Situacao == SituacaoEnvioWhatsApp.Enviado;
    }

    private void RegistrarFalha(EnvioWhatsApp registro, Exception erro, int clienteId, int usuarioId, TipoEnvioWhatsApp tipo)
    {
        registro.Situacao = SituacaoEnvioWhatsApp.Falha;
        string mensagem = erro.Message;
        if (mensagem.Length > TamanhoMaximoErro)
        {
            mensagem = mensagem.Substring(0, TamanhoMaximoErro);
        }
        registro.Erro = mensagem;
        _logger.LogError(erro, "Falha no WhatsApp ({Tipo}) da rede {ClienteId} para o usuário {UsuarioId}, tentativa {Tentativa}",
            tipo, clienteId, usuarioId, registro.Tentativas);
    }
}
