using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Previsio.Aplicacao.Autenticacao;

namespace Previsio.Api.Autenticacao;

/// <summary>
/// Usuário de cliente final de BPO só consulta: qualquer rota sem [PermiteClienteFinal] responde 403.
/// Para os demais usuários (e para rede que não é BPO) não muda nada.
/// </summary>
public class BloqueioClienteFinalFiltro : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext contexto)
    {
        if (!contexto.HttpContext.User.EhDeClienteFinal())
        {
            return;
        }
        if (Permite(contexto.ActionDescriptor))
        {
            return;
        }
        contexto.Result = new ForbidResult();
    }

    public static bool Permite(Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor descritor)
    {
        ControllerActionDescriptor? acao = descritor as ControllerActionDescriptor;
        if (acao == null)
        {
            return false;
        }
        bool naAcao = acao.MethodInfo.IsDefined(typeof(PermiteClienteFinalAttribute), true);
        bool noController = acao.ControllerTypeInfo.IsDefined(typeof(PermiteClienteFinalAttribute), true);
        return naAcao || noController;
    }
}
