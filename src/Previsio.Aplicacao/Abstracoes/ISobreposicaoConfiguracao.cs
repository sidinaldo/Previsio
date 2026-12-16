namespace Previsio.Aplicacao.Abstracoes;

/// <summary>
/// Camada da configuração com o que o admin salvou na tela "Configurações do SaaS": recebe os valores
/// já abertos ("Smtp:Host" → "smtp.gmail.com") e passa a valer por cima do appsettings e das variáveis de
/// ambiente, na hora (as opções lidas por IOptionsMonitor se atualizam sozinhas).
/// </summary>
public interface ISobreposicaoConfiguracao
{
    void Aplicar(IReadOnlyDictionary<string, string> valores);
}
