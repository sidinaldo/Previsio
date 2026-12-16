namespace Previsio.Core.Entidades;

/// <summary>
/// Caixa única do Previsio (notas@...), que recebe o que os clientes encaminham: o servidor IMAP e o token
/// do Email Worker, gravados pelo admin da Soft.IO na tela "Caixa do Previsio", e o controle de leitura.
/// Uma linha só.
/// Enquanto a tela nunca foi salva (ConfiguracaoAlteradaEm nulo), vale a seção CaixaPrevisio:* da
/// configuração do servidor. Não pertence a uma rede: cada e-mail vai para a rede do código no endereço.
/// </summary>
public class CaixaPrevisio
{
    public const int IdUnico = 1;

    public int Id { get; set; } = IdUnico;

    // Servidor da caixa (tela "Caixa do Previsio"); tudo vazio = caixa desligada
    public string Endereco { get; set; } = "";
    public string Host { get; set; } = "";
    public int Porta { get; set; } = 993;
    public bool Ssl { get; set; } = true;
    public string Usuario { get; set; } = "";
    // Senha protegida pelo IProtetorSegredos, como a das caixas legadas; nunca volta para a tela
    public string SenhaProtegida { get; set; } = "";
    // Token do Email Worker (Cloudflare), que entrega os e-mails direto na API, protegido como a senha;
    // vazio = sem entrada pelo Worker. Nunca volta para a tela
    public string TokenEntradaProtegido { get; set; } = "";
    // Quando o admin salvou a tela pela última vez; nulo = vale a configuração do servidor
    public DateTime? ConfiguracaoAlteradaEm { get; set; }

    // Controle por UID, como nas caixas legadas: independe de "lido/não lido"
    public long? UidValidity { get; set; }
    public long? UltimoUid { get; set; }

    public DateTime? UltimaConexaoEm { get; set; }
    // Último e-mail entregue pelo Email Worker
    public DateTime? UltimaEntradaEm { get; set; }
    public DateTime? UltimaFalhaConexaoEm { get; set; }
    public string? UltimoErroConexao { get; set; }

    // E-mail que falhou na leitura: depois de 3 tentativas ele é pulado, para não travar os seguintes
    public long? UidComFalha { get; set; }
    public int TentativasUidComFalha { get; set; }

    // Chegaram sem um código de rede válido no endereço (não viram nota)
    public int EmailsSemCodigo { get; set; }
    public DateTime? UltimoSemCodigoEm { get; set; }
    // Chegaram para uma rede que não está sendo processada (desativada, teste encerrado ou bloqueada)
    public int EmailsRedeParada { get; set; }
    public DateTime? UltimoRedeParadaEm { get; set; }
}
