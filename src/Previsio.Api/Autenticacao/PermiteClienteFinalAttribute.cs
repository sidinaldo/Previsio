namespace Previsio.Api.Autenticacao;

/// <summary>
/// Marca as rotas que o usuário de cliente final de BPO pode chamar (consulta dos próprios dados).
/// Toda rota sem esta marca responde 403 para ele: rota nova nasce fechada.
/// A rota marcada continua responsável por restringir os dados ao cliente final (EscopoClienteFinalService).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public class PermiteClienteFinalAttribute : Attribute
{
}
