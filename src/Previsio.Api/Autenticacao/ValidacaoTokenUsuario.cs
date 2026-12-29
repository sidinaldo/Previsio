using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;
using Previsio.Aplicacao.Autenticacao;

namespace Previsio.Api.Autenticacao;

/// <summary>
/// Roda a cada requisição, depois que a assinatura e a validade do token foram conferidas.
/// Recusa o token de usuário desativado, de cliente desativado ou emitido antes
/// de uma troca de senha. Sem isso o token continuaria valendo até expirar.
/// </summary>
public static class ValidacaoTokenUsuario
{
    public static async Task ValidarAsync(TokenValidatedContext contexto)
    {
        if (contexto.Principal == null)
        {
            contexto.Fail("Token sem usuário.");
            return;
        }

        int? usuarioId = contexto.Principal.UsuarioId();
        string carimbo = contexto.Principal.FindFirstValue(ClaimsPrevisio.Carimbo) ?? "";
        if (!usuarioId.HasValue || carimbo == "")
        {
            contexto.Fail("Token sem usuário.");
            return;
        }

        IRepositorio<Usuario> usuarios = contexto.HttpContext.RequestServices.GetRequiredService<IRepositorio<Usuario>>();
        IEscopoDados escopo = contexto.HttpContext.RequestServices.GetRequiredService<IEscopoDados>();

        // O usuário ainda não está na requisição (é isto que o valida): lê em modo sistema, só a linha dele
        using IDisposable sistema = escopo.UsarSistema();
        var situacao = await usuarios.ConsultarSomenteLeitura()
            .Where(u => u.Id == usuarioId.Value)
            .Select(u => new
            {
                u.Ativo,
                u.CarimboSeguranca,
                ClienteAtivo = u.Cliente == null || u.Cliente.Ativo,
                // Usuário de cliente final: o cliente final precisa estar ativo
                ClienteFinalAtivo = u.ClienteFinal == null || u.ClienteFinal.Ativo,
                SoCarteira = u.SoCarteira && u.Perfil == PerfilUsuario.Cliente && u.ClienteFinalId == null
                    && u.Cliente != null && u.Cliente.EhBpo,
                Carteira = u.Carteira.Select(c => c.ClienteFinalId).ToList()
            })
            .FirstOrDefaultAsync(contexto.HttpContext.RequestAborted);

        if (situacao == null || !situacao.Ativo || !situacao.ClienteAtivo || !situacao.ClienteFinalAtivo || situacao.CarimboSeguranca != carimbo)
        {
            contexto.Fail("Usuário inativo ou token revogado.");
            return;
        }

        if (situacao.SoCarteira)
        {
            // Lida a cada chamada: o filtro global do banco recorta tudo por ela
            var identidade = new ClaimsIdentity();
            identidade.AddClaim(new Claim(ClaimsPrevisio.Carteira, string.Join(",", situacao.Carteira)));
            contexto.Principal.AddIdentity(identidade);
        }
    }
}
