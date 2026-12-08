using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Resumos;

/// <summary>
/// O resumo semanal por WhatsApp: a mesma versão em texto do e-mail (ModeloEmailResumo), com o título
/// em negrito. Assim os dois canais dizem a mesma coisa e o e-mail não muda.
/// </summary>
public static class ModeloWhatsAppResumo
{
    public static string Montar(ResumoSemanal resumo, Usuario usuario, string urlFront)
    {
        string texto = ModeloEmailResumo.Montar(resumo, usuario, urlFront).Texto.TrimEnd();
        if (texto.StartsWith("Previsio "))
        {
            texto = "*Previsio*" + texto.Substring("Previsio".Length);
        }
        return texto;
    }
}
