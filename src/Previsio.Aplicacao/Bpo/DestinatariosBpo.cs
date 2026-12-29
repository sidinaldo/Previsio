using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Bpo;

/// <summary>
/// Para quem vão o alerta de vencimentos e o resumo semanal de um cliente final do BPO,
/// conforme a escolha dele (BPO, cliente final ou os dois), e os links já filtrados.
/// </summary>
public static class DestinatariosBpo
{
    /// <summary>
    /// usuariosDaRede (com a Carteira carregada): os usuários ativos (não admin) da rede do BPO, do BPO e dos clientes finais.
    /// A equipe recebe no horário do BPO e o cliente final no dele, que pode ser outro.
    /// </summary>
    public static List<Usuario> Do(ClienteFinal clienteFinal, List<Usuario> usuariosDaRede, bool naHoraDoBpo, bool naHoraDoCliente)
    {
        var lista = new List<Usuario>();
        bool paraBpo = clienteFinal.DestinoAlertas == DestinoAlertasBpo.Bpo || clienteFinal.DestinoAlertas == DestinoAlertasBpo.Ambos;
        if (naHoraDoBpo && paraBpo)
        {
            lista.AddRange(usuariosDaRede.Where(u => u.ClienteFinalId == null && u.VeClienteFinal(clienteFinal.Id)));
        }
        if (naHoraDoCliente && clienteFinal.AvisaOCliente())
        {
            lista.AddRange(usuariosDaRede.Where(u => u.ClienteFinalId == clienteFinal.Id));
        }
        return lista.OrderBy(u => u.Id).ToList();
    }

    /// <summary>
    /// Link do e-mail já no cliente final (o usuário do BPO abre o painel daquele cliente; o do
    /// cliente final já vê só o dele de qualquer jeito). Sem filtro, o link fica como está.
    /// </summary>
    public static string ComClienteFinal(string link, int? clienteFinalId)
    {
        if (!clienteFinalId.HasValue)
        {
            return link;
        }
        string separador = "?";
        if (link.Contains('?'))
        {
            separador = "&";
        }
        return link + separador + "clienteFinalId=" + clienteFinalId.Value;
    }
}
