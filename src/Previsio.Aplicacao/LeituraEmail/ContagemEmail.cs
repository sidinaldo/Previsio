namespace Previsio.Aplicacao.LeituraEmail;

/// <summary>O que saiu de um e-mail lido: notas novas, já existentes (outra via) e só em PDF.</summary>
public class ContagemEmail
{
    public int Registradas { get; set; }
    public int Duplicadas { get; set; }
    public int SoPdf { get; set; }
}
