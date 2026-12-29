using Previsio.Core.Entidades;
using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Dtos;

namespace Previsio.Aplicacao.Mapeamentos;

public static class UsuarioMapeamento
{
    public static UsuarioDto ParaDto(Usuario usuario)
    {
        var dto = new UsuarioDto();
        dto.Id = usuario.Id;
        dto.ClienteId = usuario.ClienteId;
        dto.Nome = usuario.Nome;
        dto.Email = usuario.Email;
        dto.Perfil = Perfis.Nome(usuario.Perfil);
        dto.Ativo = usuario.Ativo;
        dto.UltimoAcessoEm = usuario.UltimoAcessoEm;
        dto.ClienteFinalId = usuario.ClienteFinalId;
        if (usuario.ClienteFinal != null)
        {
            dto.ClienteFinalNome = usuario.ClienteFinal.Nome;
        }
        dto.SoCarteira = usuario.SoCarteira;
        dto.Carteira = usuario.Carteira.Select(c => c.ClienteFinalId).OrderBy(id => id).ToList();
        dto.SomenteConsulta = usuario.ClienteFinalId.HasValue;
        dto.PodeAlterarSaldoInicial = Perfis.PodeAlterarSaldoInicial(usuario.Perfil);
        return dto;
    }
}
