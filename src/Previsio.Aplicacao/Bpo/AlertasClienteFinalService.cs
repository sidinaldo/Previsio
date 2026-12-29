using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.WhatsApp;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;
using Previsio.Core.WhatsApp;

namespace Previsio.Aplicacao.Bpo;

/// <summary>
/// Configuração de cada cliente final do BPO: WhatsApp, horários do alerta e do resumo, antecedência e
/// fluxo de caixa. O que fica nulo segue o BPO.
/// </summary>
public class AlertasClienteFinalService
{
    public const string MensagemHora = "Escolha uma hora entre 0 e 23.";

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<ClienteFinal> _clientesFinais;
    private readonly IRepositorio<Usuario> _usuarios;
    private readonly IEnvioWhatsApp _whatsapp;

    public AlertasClienteFinalService(
        IRepositorio<Cliente> clientes, IRepositorio<ClienteFinal> clientesFinais, IRepositorio<Usuario> usuarios, IEnvioWhatsApp whatsapp)
    {
        _clientes = clientes;
        _clientesFinais = clientesFinais;
        _usuarios = usuarios;
        _whatsapp = whatsapp;
    }

    public async Task<Resultado<AlertasClienteFinalDto>> ObterAsync(int clienteId, int clienteFinalId, CancellationToken cancelamento)
    {
        return await ExecutarAsync(clienteId, clienteFinalId, null, cancelamento);
    }

    public async Task<Resultado<AlertasClienteFinalDto>> AlterarAsync(
        int clienteId, int clienteFinalId, AlteracaoAlertasClienteFinalDto dados, CancellationToken cancelamento)
    {
        if (!HoraValida(dados.AlertaHora) || !HoraValida(dados.ResumoHora))
        {
            return Resultado<AlertasClienteFinalDto>.Invalido(MensagemHora);
        }
        if (dados.WhatsAppAntecedenciaDias.HasValue && !AntecedenciaWhatsApp.Valida(dados.WhatsAppAntecedenciaDias.Value))
        {
            return Resultado<AlertasClienteFinalDto>.Invalido(AntecedenciaWhatsApp.MensagemInvalida);
        }
        if (dados.ResumoDia.HasValue && (dados.ResumoDia.Value < 0 || dados.ResumoDia.Value > ResumoSemanalService.TodoDiaUtil))
        {
            return Resultado<AlertasClienteFinalDto>.Invalido(ResumoSemanalService.MensagemDiaInvalido);
        }
        return await ExecutarAsync(clienteId, clienteFinalId, dados, cancelamento);
    }

    private async Task<Resultado<AlertasClienteFinalDto>> ExecutarAsync(
        int clienteId, int clienteFinalId, AlteracaoAlertasClienteFinalDto? dados, CancellationToken cancelamento)
    {
        Cliente? bpo = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (bpo == null)
        {
            return Resultado<AlertasClienteFinalDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        if (!bpo.EhBpo)
        {
            return Resultado<AlertasClienteFinalDto>.Invalido(ClientesFinaisService.MensagemNaoBpo);
        }
        ClienteFinal? clienteFinal = await _clientesFinais.Consultar()
            .FirstOrDefaultAsync(f => f.Id == clienteFinalId && f.ClienteId == clienteId, cancelamento);
        if (clienteFinal == null)
        {
            return Resultado<AlertasClienteFinalDto>.NaoEncontrado(EscopoClienteFinalService.MensagemNaoEncontrado);
        }
        if (dados != null)
        {
            clienteFinal.WhatsAppAlertaAtivo = dados.WhatsAppAlertaAtivo;
            clienteFinal.WhatsAppResumoAtivo = dados.WhatsAppResumoAtivo;
            clienteFinal.AlertaVencimentosHora = dados.AlertaHora;
            clienteFinal.WhatsAppAntecedenciaDias = dados.WhatsAppAntecedenciaDias;
            clienteFinal.ResumoSemanalDia = dados.ResumoDia;
            clienteFinal.ResumoSemanalHora = dados.ResumoHora;
            clienteFinal.MostrarFluxoCaixa = dados.MostrarFluxoCaixa;
            await _clientesFinais.SalvarAsync(cancelamento);
        }

        var dto = new AlertasClienteFinalDto();
        dto.ClienteFinalId = clienteFinal.Id;
        dto.DestinoAlertas = clienteFinal.DestinoAlertas.ToString();
        dto.WhatsAppAlertaAtivo = clienteFinal.WhatsAppAlertaAtivo;
        dto.WhatsAppResumoAtivo = clienteFinal.WhatsAppResumoAtivo;
        dto.AlertaHora = clienteFinal.AlertaVencimentosHora;
        dto.WhatsAppAntecedenciaDias = clienteFinal.WhatsAppAntecedenciaDias;
        dto.ResumoDia = clienteFinal.ResumoSemanalDia;
        dto.ResumoHora = clienteFinal.ResumoSemanalHora;
        dto.MostrarFluxoCaixa = clienteFinal.MostrarFluxoCaixa;
        dto.BpoAlertaHora = bpo.AlertaVencimentosHora;
        dto.BpoWhatsAppAntecedenciaDias = bpo.WhatsAppAntecedenciaDias;
        dto.BpoResumoDia = bpo.ResumoSemanalDia;
        dto.BpoResumoHora = bpo.ResumoSemanalHora;
        dto.BpoMostrarFluxoCaixa = bpo.MostrarFluxoCaixa;
        dto.BpoEmailAlertaAtivo = bpo.AlertaVencimentosAtivo;
        dto.BpoEmailResumoAtivo = bpo.ResumoSemanalAtivo;
        dto.WhatsAppDisponivel = _whatsapp.Configurado;
        dto.WhatsAppDestinatarios = await DestinatariosWhatsApp
            .DoClienteFinal(_usuarios.ConsultarSomenteLeitura(), clienteId, clienteFinalId).CountAsync(cancelamento);
        return Resultado<AlertasClienteFinalDto>.Ok(dto);
    }

    private static bool HoraValida(int? hora)
    {
        return !hora.HasValue || (hora.Value >= 0 && hora.Value <= 23);
    }
}
