namespace Previsio.Core.Entidades;

/// <summary>
/// O que precisa de alguém no Previsio (sininho e e-mail de avisos).
/// </summary>
public enum TipoAviso
{
    // Nota que o Previsio não consegue lançar sozinho: CNPJ não cadastrado,
    // sem vencimentos no XML ou erro no Bling depois de todas as tentativas
    NotaComProblema = 0,

    // Empresa ativa sem conexão com o Bling: as notas dela ficam paradas
    BlingDesconectado = 1,

    // O Previsio não consegue entrar na caixa de e-mail (senha trocada, IMAP desligado)
    CaixaEmailFalhando = 2,

    // Contas a pagar em aberto no Bling com vencimento passado há mais dias que a tolerância da rede
    ContasVencidas = 3,

    // No último dia com envio, o WhatsApp falhou com todos os destinatários (número bloqueado
    // ou desconectado). Os alertas continuam indo por e-mail.
    WhatsAppFalhando = 4,

    // A busca na SEFAZ da empresa não roda ou foi recusada: certificado vencido ou que não abre,
    // falta a UF, consulta recusada ou a SEFAZ pausou o CNPJ por 1 hora (656)
    SefazFalhando = 5
}
