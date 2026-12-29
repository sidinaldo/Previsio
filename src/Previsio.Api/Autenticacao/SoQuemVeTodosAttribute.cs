namespace Previsio.Api.Autenticacao;

/// <summary>
/// Marca as rotas que mudam algo da rede toda (configuração geral, CNPJ novo): quem só tem acesso à
/// própria carteira de clientes finais recebe 403. Para os demais usuários não muda nada.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public class SoQuemVeTodosAttribute : Attribute
{
}
