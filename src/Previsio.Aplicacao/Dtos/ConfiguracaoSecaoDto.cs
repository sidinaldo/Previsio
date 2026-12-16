namespace Previsio.Aplicacao.Dtos;

/// <summary>
/// O que toda seção da tela "Configurações do SaaS" diz: de onde vem o que está valendo e se está ligada.
/// </summary>
public abstract class ConfiguracaoSecaoDto
{
    // "Tela" (salva na tela), "Servidor" (appsettings ou variáveis de ambiente; a tela nunca foi salva)
    // ou "Nenhuma" (nada configurado)
    public string Origem { get; set; } = "";
    public DateTime? AlteradaEm { get; set; }
    // Tem o mínimo para funcionar (o serviço está ligado)
    public bool Configurada { get; set; }
}
