using Previsio.Aplicacao.Dtos;

namespace Previsio.Aplicacao.Abstracoes;

/// <summary>
/// Testes da tela "Configurações do SaaS" com os dados digitados, sem gravar nada. Recusa do serviço volta
/// como Conectou = false e a frase para a tela; o detalhe técnico fica no log.
/// </summary>
public interface ITesteServicosSaas
{
    // Manda um e-mail de teste para "para" pelo servidor SMTP informado (com a senha já resolvida)
    Task<ResultadoTesteEmailDto> EnviarEmailTesteAsync(DadosSmtpDto servidor, string para, CancellationToken cancelamento);

    // Confere a chave da API do Asaas no ambiente informado (consulta só leitura)
    Task<ResultadoTesteEmailDto> TestarAsaasAsync(string baseUrl, string apiKey, CancellationToken cancelamento);

    // Confere a chave e a instância na Evolution API (estado da conexão do número)
    Task<ResultadoTesteEmailDto> TestarWhatsAppAsync(string baseUrl, string apiKey, string instancia, CancellationToken cancelamento);
}
