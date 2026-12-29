using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Previsio.Aplicacao.Autenticacao;

namespace Previsio.Api.Autenticacao;

/// <summary>
/// Quem só vê a própria carteira não chama as rotas marcadas com [SoQuemVeTodos]. Os dados das outras
/// rotas já saem recortados pelo filtro global do banco (IEscopoDados.Carteira).
/// </summary>
public class BloqueioCarteiraFiltro : IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext contexto)
    {
        if (!contexto.HttpContext.User.SoCarteira())
        {
            return;
        }
        if (SoQuemVeTodos(contexto.ActionDescriptor))
        {
            contexto.Result = new ForbidResult();
        }
    }

    public static bool SoQuemVeTodos(Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor descritor)
    {
        ControllerActionDescriptor? acao = descritor as ControllerActionDescriptor;
        if (acao == null)
        {
            return false;
        }
        return acao.MethodInfo.IsDefined(typeof(SoQuemVeTodosAttribute), true)
            || acao.ControllerTypeInfo.IsDefined(typeof(SoQuemVeTodosAttribute), true);
    }
}
