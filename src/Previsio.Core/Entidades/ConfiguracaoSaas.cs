namespace Previsio.Core.Entidades;

/// <summary>
/// Um valor das configurações do SaaS salvo pelo admin da Soft.IO na tela "Configurações do SaaS"
/// (ex.: "Smtp:Host"). Sobrepõe o appsettings e as variáveis de ambiente, mas só existe para as chaves
/// do catálogo da tela (e-mail de saída, Asaas, cobrança e WhatsApp). Seção sem nenhuma linha aqui
/// = vale a configuração do servidor. A seção "Entrada de notas" (CaixaPrevisio:*) mora na mesma tabela,
/// mas é lida direto pelo CaixaPrevisioConfiguracaoService, sem passar pela sobreposição. Não pertence a uma rede.
/// </summary>
public class ConfiguracaoSaas
{
    // Caminho da configuração, como no appsettings: "Secao:Campo"
    public string Chave { get; set; } = "";
    // Senhas e chaves de API: protegidas pelo IProtetorSegredos (Protegido = true)
    public string Valor { get; set; } = "";
    public bool Protegido { get; set; }
    public DateTime AlteradaEm { get; set; }
}
