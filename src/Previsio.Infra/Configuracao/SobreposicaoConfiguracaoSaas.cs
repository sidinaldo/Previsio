using Microsoft.Extensions.Configuration;
using Previsio.Aplicacao.Abstracoes;

namespace Previsio.Infra.Configuracao;

/// <summary>
/// A última camada da configuração: o que o admin salvou na tela "Configurações do SaaS". Entra por
/// último no builder (vale mais que o appsettings e as variáveis de ambiente) e começa vazia; a API
/// preenche ao subir e a cada gravação da tela. Ao trocar os valores, avisa a configuração e as opções
/// lidas por IOptionsMonitor passam a ver os novos na hora, sem reiniciar.
/// É a mesma instância como fonte (builder) e como provedor (DI).
/// </summary>
public class SobreposicaoConfiguracaoSaas : ConfigurationProvider, IConfigurationSource, ISobreposicaoConfiguracao
{
    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return this;
    }

    public void Aplicar(IReadOnlyDictionary<string, string> valores)
    {
        var dados = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> item in valores)
        {
            dados[item.Key] = item.Value;
        }
        Data = dados;
        OnReload();
    }
}
