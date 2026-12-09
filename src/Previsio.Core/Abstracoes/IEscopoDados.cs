namespace Previsio.Core.Abstracoes;

/// <summary>
/// Qual rede os dados podem mostrar agora: o filtro global do banco (HasQueryFilter) lê daqui.
/// - Usuário de rede (e de cliente final): só a rede dele (claim cliente_id).
/// - Admin da Soft.IO: todas as redes.
/// - Sem usuário (job, rota anônima): nada, até o código declarar o escopo (falha fechada).
/// Os jobs processam uma rede por vez com UsarRede; os poucos trechos que precisam ver mais de uma
/// rede (login, webhook, descobrir as redes de um job) declaram UsarSistema, num bloco using.
/// As checagens das rotas (PodeAcessarCliente, AcessoEmpresaService) continuam: o filtro é a segunda camada.
/// </summary>
public interface IEscopoDados
{
    /// <summary>Filtro desligado: admin da Soft.IO ou trecho de sistema declarado.</summary>
    bool VeTodasAsRedes { get; }

    /// <summary>A rede visível; nulo (sem VeTodasAsRedes) = não vê dado de nenhuma rede.</summary>
    int? ClienteId { get; }

    /// <summary>Desliga o filtro até o Dispose. Só para o que precisa ver mais de uma rede.</summary>
    IDisposable UsarSistema();

    /// <summary>Mostra só a rede informada até o Dispose (a rede que o job está processando).</summary>
    IDisposable UsarRede(int clienteId);
}
