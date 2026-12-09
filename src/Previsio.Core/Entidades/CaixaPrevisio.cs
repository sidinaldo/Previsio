namespace Previsio.Core.Entidades;

/// <summary>
/// Controle de leitura da caixa única do Previsio (notas@...), que recebe o que os clientes encaminham.
/// Uma linha só. O servidor, o usuário e a senha ficam na configuração (CaixaPrevisio:*), não no banco.
/// Não pertence a uma rede: cada e-mail vai para a rede do código no endereço.
/// </summary>
public class CaixaPrevisio
{
    public const int IdUnico = 1;

    public int Id { get; set; } = IdUnico;

    // Controle por UID, como nas caixas legadas: independe de "lido/não lido"
    public long? UidValidity { get; set; }
    public long? UltimoUid { get; set; }

    public DateTime? UltimaConexaoEm { get; set; }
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
