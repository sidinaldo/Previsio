using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;
using Previsio.Core.WhatsApp;

namespace Previsio.Aplicacao.WhatsApp;

/// <summary>
/// Cada usuário cadastra o próprio WhatsApp e autoriza (ou retira) o envio dos alertas.
/// O consentimento é sempre de quem recebe: ninguém liga o WhatsApp de outra pessoa.
/// </summary>
public class MeuWhatsAppService
{
    public const string MensagemOptInSemTelefone = "Informe o número para autorizar o envio pelo WhatsApp.";

    private readonly IRepositorio<Usuario> _usuarios;
    private readonly TimeProvider _relogio;

    public MeuWhatsAppService(IRepositorio<Usuario> usuarios, TimeProvider relogio)
    {
        _usuarios = usuarios;
        _relogio = relogio;
    }

    public async Task<Resultado<MeuWhatsAppDto>> ObterAsync(int usuarioId, CancellationToken cancelamento)
    {
        Usuario? usuario = await _usuarios.ConsultarSomenteLeitura().FirstOrDefaultAsync(u => u.Id == usuarioId, cancelamento);
        if (usuario == null)
        {
            return Resultado<MeuWhatsAppDto>.NaoEncontrado(null);
        }
        return Resultado<MeuWhatsAppDto>.Ok(ParaDto(usuario));
    }

    public async Task<Resultado<MeuWhatsAppDto>> AlterarAsync(int usuarioId, MeuWhatsAppDto dados, CancellationToken cancelamento)
    {
        Usuario? usuario = await _usuarios.Consultar().FirstOrDefaultAsync(u => u.Id == usuarioId, cancelamento);
        if (usuario == null)
        {
            return Resultado<MeuWhatsAppDto>.NaoEncontrado(null);
        }

        string? telefone = null;
        if (!string.IsNullOrWhiteSpace(dados.Telefone))
        {
            telefone = TelefoneWhatsApp.Normalizar(dados.Telefone);
            if (telefone == null)
            {
                return Resultado<MeuWhatsAppDto>.Invalido(TelefoneWhatsApp.MensagemInvalido);
            }
        }
        if (dados.OptIn && telefone == null)
        {
            return Resultado<MeuWhatsAppDto>.Invalido(MensagemOptInSemTelefone);
        }

        // Trocar de número pede o consentimento de novo
        bool numeroMudou = telefone != usuario.WhatsAppTelefone;
        usuario.WhatsAppTelefone = telefone;
        if (dados.OptIn)
        {
            if (!usuario.WhatsAppOptIn || numeroMudou)
            {
                usuario.WhatsAppOptInEm = _relogio.GetUtcNow().UtcDateTime;
            }
            usuario.WhatsAppOptIn = true;
        }
        else
        {
            usuario.WhatsAppOptIn = false;
            usuario.WhatsAppOptInEm = null;
        }
        await _usuarios.SalvarAsync(cancelamento);
        return Resultado<MeuWhatsAppDto>.Ok(ParaDto(usuario));
    }

    private static MeuWhatsAppDto ParaDto(Usuario usuario)
    {
        var dto = new MeuWhatsAppDto();
        dto.Telefone = usuario.WhatsAppTelefone;
        dto.OptIn = usuario.WhatsAppOptIn;
        dto.OptInEm = usuario.WhatsAppOptInEm;
        dto.RecebeAlertasDaRede = usuario.Perfil != PerfilUsuario.Admin && usuario.ClienteId.HasValue;
        return dto;
    }
}
