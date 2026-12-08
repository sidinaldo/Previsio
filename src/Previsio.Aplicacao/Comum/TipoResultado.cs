namespace Previsio.Aplicacao.Comum;

/// <summary>
/// Como terminou uma operação de serviço. O controller traduz em resposta HTTP.
/// </summary>
public enum TipoResultado
{
    Sucesso,
    NaoEncontrado,
    Invalido,
    Conflito,
    // Existe, mas quem pediu não pode ver (usuário de cliente final fora do próprio escopo)
    Proibido
}
