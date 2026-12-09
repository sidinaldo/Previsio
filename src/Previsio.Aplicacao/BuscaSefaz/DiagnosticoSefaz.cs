using Previsio.Core.Entidades;
using Previsio.Core.Sefaz;

namespace Previsio.Aplicacao.BuscaSefaz;

/// <summary>
/// A busca na SEFAZ de uma empresa precisa de alguém? Usado no aviso (SefazFalhando) e na tela Saúde.
/// - Certificado vencido e falta de UF aparecem na hora, mesmo antes da próxima busca.
/// - Certificado que não abre, consulta recusada e a pausa de 1 hora (656) vêm da última busca.
/// - Sem certificado (nem da empresa nem da matriz) não é falha: o certificado é opcional e as notas
///   podem chegar pelo encaminhamento.
/// </summary>
public static class DiagnosticoSefaz
{
    public const string AcaoEmpresas = "Corrija em Empresas.";

    public static ProblemaSefazAtual? Problema(Empresa empresa, List<Empresa> daRede, DateTime agoraUtc)
    {
        if (!empresa.Ativo || !empresa.SefazBuscaAtiva)
        {
            return null;
        }
        Empresa? dono = BuscaCompletaSefazService.DonoDoCertificado(empresa, daRede);
        if (dono == null)
        {
            return null;
        }
        if (dono.CertificadoValidoAte.HasValue && dono.CertificadoValidoAte.Value < agoraUtc)
        {
            return Novo(ProblemaSefaz.CertificadoVencido, "O certificado A1 de " + dono.Nome + " venceu em "
                + dono.CertificadoValidoAte.Value.ToString("dd/MM/yyyy") + ": a busca na SEFAZ parou. Envie o certificado novo em Empresas.");
        }
        if (!UfIbge.Valida(empresa.Uf) && !UfIbge.Valida(dono.Uf))
        {
            return Novo(ProblemaSefaz.SemUf, "Falta a UF da empresa: a SEFAZ não aceita a consulta sem ela. Informe a UF junto com o certificado em Empresas.");
        }
        if (ProblemaSefaz.PedeAcao(empresa.SefazProblema))
        {
            string situacao = empresa.SefazSituacao ?? "";
            if (empresa.SefazProblema == ProblemaSefaz.Pausada)
            {
                return Novo(ProblemaSefaz.Pausada, situacao + " Se repetir, confira se outro sistema consulta a SEFAZ com o mesmo certificado.");
            }
            return Novo(empresa.SefazProblema!, situacao + " " + AcaoEmpresas);
        }
        return null;
    }

    private static ProblemaSefazAtual Novo(string codigo, string mensagem)
    {
        var problema = new ProblemaSefazAtual();
        problema.Codigo = codigo;
        problema.Mensagem = mensagem.Trim();
        return problema;
    }
}
