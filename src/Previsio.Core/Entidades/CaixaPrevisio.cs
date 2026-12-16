namespace Previsio.Core.Entidades;

/// <summary>
/// Controle de leitura da caixa única do Previsio (notas@...), que recebe o que os clientes encaminham:
/// UID, falhas de conexão e contadores. Uma linha só.
/// O servidor, o usuário, a senha e o token do Email Worker ficam em configuracoes_saas (chaves CaixaPrevisio:*,
/// seção "Entrada de notas" da tela Configurações do SaaS) ou, enquanto a seção nunca foi salva, na configuração
/// do servidor. Não pertence a uma rede: cada e-mail vai para a rede do código no endereço.
/// </summary>
public class CaixaPrevisio
{
    public const int IdUnico = 1;

    public int Id { get; set; } = IdUnico;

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
