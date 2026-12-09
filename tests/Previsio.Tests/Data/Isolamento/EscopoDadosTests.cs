using Previsio.Aplicacao.Autenticacao;
using Previsio.Aplicacao.Comum;
using Previsio.Tests.Apoio;
using Xunit;

namespace Previsio.Tests.Data.Isolamento;

public class EscopoDadosTests
{
    [Fact]
    public void Sem_usuario_nao_ve_nenhuma_rede()
    {
        EscopoDados escopo = EscopoDados.SemUsuario();

        Assert.False(escopo.VeTodasAsRedes);
        Assert.Null(escopo.ClienteId);
    }

    [Fact]
    public void Usuario_de_rede_ve_a_rede_do_token_e_admin_ve_todas()
    {
        var daRede = new EscopoDados(() => UsuarioDeTeste.Principal(5, Perfis.Cliente, 7));
        var admin = new EscopoDados(() => UsuarioDeTeste.PrincipalAdmin());

        Assert.False(daRede.VeTodasAsRedes);
        Assert.Equal(7, daRede.ClienteId);
        Assert.True(admin.VeTodasAsRedes);
        Assert.Null(admin.ClienteId);
    }

    [Fact]
    public void O_usuario_e_lido_na_hora_de_cada_consulta()
    {
        System.Security.Claims.ClaimsPrincipal? usuario = null;
        var escopo = new EscopoDados(() => usuario);
        Assert.Null(escopo.ClienteId);

        // A autenticação acontece depois de o escopo ser criado
        usuario = UsuarioDeTeste.Principal(5, Perfis.Cliente, 9);

        Assert.Equal(9, escopo.ClienteId);
    }

    [Fact]
    public void Escopos_declarados_empilham_e_voltam_ao_anterior()
    {
        var escopo = new EscopoDados(() => UsuarioDeTeste.Principal(5, Perfis.Cliente, 7));

        using (escopo.UsarSistema())
        {
            Assert.True(escopo.VeTodasAsRedes);
            using (escopo.UsarRede(3))
            {
                Assert.False(escopo.VeTodasAsRedes);
                Assert.Equal(3, escopo.ClienteId);
            }
            Assert.True(escopo.VeTodasAsRedes);
        }
        Assert.False(escopo.VeTodasAsRedes);
        Assert.Equal(7, escopo.ClienteId);
    }

    [Fact]
    public void Sair_duas_vezes_nao_desfaz_outro_escopo()
    {
        EscopoDados escopo = EscopoDados.SemUsuario();
        IDisposable rede = escopo.UsarRede(3);
        rede.Dispose();
        using (escopo.UsarRede(4))
        {
            rede.Dispose();
            Assert.Equal(4, escopo.ClienteId);
        }
    }
}
