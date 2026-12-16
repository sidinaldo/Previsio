using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Previsio.Aplicacao.Abstracoes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Email;
using Previsio.Core.Abstracoes;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.LeituraEmail;

/// <summary>
/// Servidor da caixa única do Previsio, configurado pelo admin da Soft.IO na tela "Caixa do Previsio"
/// e gravado na tabela caixa_previsio (senha e token do Email Worker protegidos, nunca devolvidos).
/// A caixa recebe por leitura IMAP, pelo Email Worker do Cloudflare ou pelos dois (o IMAP vira a caixa
/// reserva, para onde o Worker manda o que a API não aceitou).
/// Enquanto a tela nunca foi salva, vale a seção CaixaPrevisio:* da configuração do servidor; depois
/// de salva, vale só a tela (inclusive para desligar a caixa).
/// </summary>
public class CaixaPrevisioConfiguracaoService
{
    public const string OrigemTela = "Tela";
    public const string OrigemServidor = "Servidor";
    public const string OrigemNenhuma = "Nenhuma";

    public const string MensagemSenhaCaixaNova = "Informe a senha da caixa (no Gmail, a senha de app): o servidor ou o usuário mudou.";
    public const string MensagemSemSenha = "Informe a senha da caixa (no Gmail, a senha de app).";
    public const string MensagemSenhaIlegivel = "A senha gravada não pôde ser aberta. Informe a senha da caixa de novo.";
    public const string MensagemSemEntrada = "Configure a leitura por IMAP ou gere o token do Email Worker: sem um dos dois, nenhum e-mail chega ao Previsio.";
    public const string MensagemTokenInvalido = "O token do Email Worker precisa ter de 32 a 200 letras, números, \"-\" ou \"_\" (use Gerar token).";

    private const int TamanhoMaximo = 200;
    private const int TamanhoMinimoToken = 32;

    private readonly IRepositorio<CaixaPrevisio> _caixas;
    private readonly IProtetorSegredos _protetor;
    private readonly CaixaPrevisioOptions _servidor;
    private readonly TimeProvider _relogio;
    private readonly TesteEmailService? _teste;

    // "teste" opcional: só a tela testa a conexão
    public CaixaPrevisioConfiguracaoService(
        IRepositorio<CaixaPrevisio> caixas,
        IProtetorSegredos protetor,
        IOptions<CaixaPrevisioOptions> servidor,
        TimeProvider relogio,
        TesteEmailService? teste = null)
    {
        _caixas = caixas;
        _protetor = protetor;
        _servidor = servidor.Value;
        _relogio = relogio;
        _teste = teste;
    }

    /// <summary>Endereço e servidor em vigor, sem a senha (endereços das redes, Saúde e leitura).</summary>
    public async Task<CaixaPrevisioOptions> VigenteAsync(CancellationToken cancelamento)
    {
        CaixaPrevisio? caixa = await LinhaAsync(cancelamento);
        return Vigente(caixa);
    }

    /// <summary>
    /// A senha em vigor, aberta, só para a leitura da caixa. Lança exceção se a senha gravada não
    /// puder ser aberta (chaves de proteção trocadas): a leitura registra como falha de conexão.
    /// </summary>
    public async Task<string> SenhaAsync(CancellationToken cancelamento)
    {
        CaixaPrevisio? caixa = await LinhaAsync(cancelamento);
        if (!DaTela(caixa))
        {
            return _servidor.Senha;
        }
        if (caixa!.SenhaProtegida == "")
        {
            return "";
        }
        return _protetor.Revelar(caixa.SenhaProtegida);
    }

    public async Task<CaixaPrevisioConfiguracaoDto> ObterAsync(CancellationToken cancelamento)
    {
        CaixaPrevisio? caixa = await LinhaAsync(cancelamento);
        return ParaDto(caixa);
    }

    /// <summary>
    /// Grava a caixa e passa a valer só a tela. Mudar o servidor ou o usuário exige a senha e recomeça a
    /// leitura (últimos 30 dias da caixa nova); a falha de conexão anterior é esquecida. Servidor e usuário
    /// vazios deixam só o Email Worker, que então precisa de token.
    /// </summary>
    public async Task<Resultado<CaixaPrevisioConfiguracaoDto>> SalvarAsync(DadosCaixaPrevisioDto dados, CancellationToken cancelamento)
    {
        DadosCaixaPrevisioDto nova = Normalizar(dados);
        bool desligar = nova.Endereco == "" && nova.Host == "" && nova.Usuario == "";
        bool leImap = nova.Host != "" || nova.Usuario != "";
        if (!leImap && (nova.Porta <= 0 || nova.Porta > 65535))
        {
            nova.Porta = 993;
        }
        if (!desligar)
        {
            Resultado validacao = Validar(nova, leImap);
            if (!validacao.Sucesso)
            {
                return Resultado<CaixaPrevisioConfiguracaoDto>.Invalido(validacao.Mensagem!);
            }
        }

        CaixaPrevisio? caixa = await _caixas.Consultar().FirstOrDefaultAsync(c => c.Id == CaixaPrevisio.IdUnico, cancelamento);
        CaixaPrevisioOptions atual = Vigente(caixa);
        bool mudouCaixa = MudouCaixa(atual, nova);
        string senhaDigitada = dados.Senha ?? "";

        string senhaProtegida = "";
        if (!desligar && leImap)
        {
            if (senhaDigitada.Trim() != "")
            {
                senhaProtegida = _protetor.Proteger(senhaDigitada);
            }
            else
            {
                if (mudouCaixa)
                {
                    return Resultado<CaixaPrevisioConfiguracaoDto>.Invalido(MensagemSenhaCaixaNova);
                }
                senhaProtegida = SenhaProtegidaAtual(caixa);
                if (senhaProtegida == "")
                {
                    return Resultado<CaixaPrevisioConfiguracaoDto>.Invalido(MensagemSemSenha);
                }
            }
        }

        string tokenProtegido = "";
        if (!desligar)
        {
            string tokenDigitado = (dados.TokenEntrada ?? "").Trim();
            if (dados.RemoverTokenEntrada)
            {
                tokenProtegido = "";
            }
            else if (tokenDigitado != "")
            {
                if (!TokenValido(tokenDigitado))
                {
                    return Resultado<CaixaPrevisioConfiguracaoDto>.Invalido(MensagemTokenInvalido);
                }
                tokenProtegido = _protetor.Proteger(tokenDigitado);
            }
            else
            {
                tokenProtegido = TokenProtegidoAtual(caixa);
            }
            if (!leImap && tokenProtegido == "")
            {
                return Resultado<CaixaPrevisioConfiguracaoDto>.Invalido(MensagemSemEntrada);
            }
        }

        bool mudouConexao = mudouCaixa || desligar || senhaDigitada.Trim() != ""
            || atual.Porta != nova.Porta || atual.Ssl != nova.Ssl;

        if (caixa == null)
        {
            caixa = new CaixaPrevisio();
            _caixas.Adicionar(caixa);
        }
        caixa.Endereco = nova.Endereco;
        caixa.Host = nova.Host;
        caixa.Porta = nova.Porta;
        caixa.Ssl = nova.Ssl;
        caixa.Usuario = nova.Usuario;
        caixa.SenhaProtegida = senhaProtegida;
        caixa.TokenEntradaProtegido = tokenProtegido;
        caixa.ConfiguracaoAlteradaEm = _relogio.GetUtcNow().UtcDateTime;
        if (mudouCaixa)
        {
            // Outra caixa: o UID da anterior não vale nela
            caixa.UidValidity = null;
            caixa.UltimoUid = null;
            caixa.UidComFalha = null;
            caixa.TentativasUidComFalha = 0;
        }
        if (mudouConexao)
        {
            // O erro era da conexão anterior; a próxima leitura diz se a nova funciona
            caixa.UltimaFalhaConexaoEm = null;
            caixa.UltimoErroConexao = null;
        }
        await _caixas.SalvarAsync(cancelamento);
        return Resultado<CaixaPrevisioConfiguracaoDto>.Ok(ParaDto(caixa));
    }

    /// <summary>
    /// Conecta e entra na caixa com os dados digitados, sem ler nem gravar nada. Senha vazia usa a
    /// gravada, se a caixa (servidor e usuário) não mudou.
    /// </summary>
    public async Task<Resultado<ResultadoTesteEmailDto>> TestarAsync(DadosCaixaPrevisioDto dados, CancellationToken cancelamento)
    {
        if (_teste == null)
        {
            throw new InvalidOperationException("Teste de conexão não configurado.");
        }
        DadosCaixaPrevisioDto nova = Normalizar(dados);
        if (nova.Host == "" || nova.Usuario == "")
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido("Informe o servidor IMAP e o usuário da caixa.");
        }
        if (nova.Porta <= 0 || nova.Porta > 65535)
        {
            return Resultado<ResultadoTesteEmailDto>.Invalido("Informe uma porta entre 1 e 65535 (no Gmail, 993).");
        }

        string senha = dados.Senha ?? "";
        if (senha.Trim() == "")
        {
            CaixaPrevisio? caixa = await LinhaAsync(cancelamento);
            if (MudouCaixa(Vigente(caixa), nova))
            {
                return Resultado<ResultadoTesteEmailDto>.Invalido(MensagemSenhaCaixaNova);
            }
            try
            {
                senha = await SenhaAsync(cancelamento);
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return Resultado<ResultadoTesteEmailDto>.Invalido(MensagemSenhaIlegivel);
            }
            if (senha == "")
            {
                return Resultado<ResultadoTesteEmailDto>.Invalido(MensagemSemSenha);
            }
        }

        return Resultado<ResultadoTesteEmailDto>.Ok(
            await _teste.ConectarAsync(nova.Host, nova.Porta, nova.Ssl, nova.Usuario, senha, cancelamento));
    }

    /// <summary>
    /// O token que o Email Worker mandou é o da caixa em vigor (comparação em tempo constante). Sem token
    /// gravado, ou com o token gravado ilegível (chaves de proteção trocadas), nada entra.
    /// </summary>
    public async Task<bool> TokenEntradaValidoAsync(string? token, CancellationToken cancelamento)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }
        CaixaPrevisio? caixa = await LinhaAsync(cancelamento);
        string esperado;
        if (DaTela(caixa))
        {
            if (caixa!.TokenEntradaProtegido == "")
            {
                return false;
            }
            try
            {
                esperado = _protetor.Revelar(caixa.TokenEntradaProtegido);
            }
            catch (CryptographicException)
            {
                return false;
            }
        }
        else
        {
            esperado = _servidor.TokenEntrada.Trim();
        }
        if (esperado == "")
        {
            return false;
        }
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(esperado), Encoding.UTF8.GetBytes(token.Trim()));
    }

    private Task<CaixaPrevisio?> LinhaAsync(CancellationToken cancelamento)
    {
        return _caixas.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == CaixaPrevisio.IdUnico, cancelamento);
    }

    private static bool DaTela(CaixaPrevisio? caixa)
    {
        return caixa != null && caixa.ConfiguracaoAlteradaEm.HasValue;
    }

    // O que está valendo, sempre sem a senha
    private CaixaPrevisioOptions Vigente(CaixaPrevisio? caixa)
    {
        var opcoes = new CaixaPrevisioOptions();
        if (DaTela(caixa))
        {
            opcoes.Endereco = caixa!.Endereco;
            opcoes.Host = caixa.Host;
            opcoes.Porta = caixa.Porta;
            opcoes.Ssl = caixa.Ssl;
            opcoes.Usuario = caixa.Usuario;
            opcoes.RecebePeloWorker = caixa.TokenEntradaProtegido != "";
        }
        else
        {
            opcoes.Endereco = _servidor.Endereco.Trim();
            opcoes.Host = _servidor.Host.Trim();
            opcoes.Porta = _servidor.Porta;
            opcoes.Ssl = _servidor.Ssl;
            opcoes.Usuario = _servidor.Usuario.Trim();
            opcoes.RecebePeloWorker = _servidor.TokenEntrada.Trim() != "";
        }
        return opcoes;
    }

    // O token em vigor, protegido para gravar: o da tela, ou o da configuração do servidor
    private string TokenProtegidoAtual(CaixaPrevisio? caixa)
    {
        if (DaTela(caixa))
        {
            return caixa!.TokenEntradaProtegido;
        }
        string doServidor = _servidor.TokenEntrada.Trim();
        if (doServidor == "")
        {
            return "";
        }
        return _protetor.Proteger(doServidor);
    }

    // A senha em vigor, protegida para gravar: a da tela, ou a da configuração do servidor
    private string SenhaProtegidaAtual(CaixaPrevisio? caixa)
    {
        if (DaTela(caixa))
        {
            return caixa!.SenhaProtegida;
        }
        if (_servidor.Senha == "")
        {
            return "";
        }
        return _protetor.Proteger(_servidor.Senha);
    }

    private CaixaPrevisioConfiguracaoDto ParaDto(CaixaPrevisio? caixa)
    {
        CaixaPrevisioOptions vigente = Vigente(caixa);
        var dto = new CaixaPrevisioConfiguracaoDto();
        dto.Endereco = vigente.Endereco;
        dto.Host = vigente.Host;
        dto.Porta = vigente.Porta;
        dto.Ssl = vigente.Ssl;
        dto.Usuario = vigente.Usuario;
        dto.Configurada = vigente.Configurada;
        dto.LeImap = vigente.LeImap;
        dto.TokenEntradaInformado = vigente.RecebePeloWorker;
        if (caixa != null)
        {
            dto.UltimaEntradaEm = caixa.UltimaEntradaEm;
        }
        if (DaTela(caixa))
        {
            dto.Origem = OrigemTela;
            dto.SenhaInformada = caixa!.SenhaProtegida != "";
            dto.AlteradaEm = caixa.ConfiguracaoAlteradaEm;
        }
        else if (vigente.Configurada)
        {
            dto.Origem = OrigemServidor;
            dto.SenhaInformada = _servidor.Senha != "";
        }
        else
        {
            dto.Origem = OrigemNenhuma;
        }
        return dto;
    }

    // Outra caixa = outro servidor ou outro usuário (sem diferenciar maiúsculas)
    private static bool MudouCaixa(CaixaPrevisioOptions atual, DadosCaixaPrevisioDto nova)
    {
        if (!string.Equals(atual.Host.Trim(), nova.Host, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return !string.Equals(atual.Usuario.Trim(), nova.Usuario, StringComparison.OrdinalIgnoreCase);
    }

    private static DadosCaixaPrevisioDto Normalizar(DadosCaixaPrevisioDto dados)
    {
        var nova = new DadosCaixaPrevisioDto();
        nova.Endereco = (dados.Endereco ?? "").Trim().ToLowerInvariant();
        nova.Host = (dados.Host ?? "").Trim().ToLowerInvariant();
        nova.Porta = dados.Porta;
        nova.Ssl = dados.Ssl;
        nova.Usuario = (dados.Usuario ?? "").Trim();
        return nova;
    }

    private static Resultado Validar(DadosCaixaPrevisioDto nova, bool leImap)
    {
        if (!EnderecoValido(nova.Endereco))
        {
            return Resultado.Invalido("Informe o endereço da caixa (ex.: notas@seudominio.com.br), sem \"+\" antes do @: o Previsio acrescenta +código para cada rede.");
        }
        if (!leImap)
        {
            return Resultado.Ok();
        }
        if (nova.Host == "" || nova.Host.Length > TamanhoMaximo || nova.Host.Any(char.IsWhiteSpace))
        {
            return Resultado.Invalido("Informe o servidor IMAP da caixa (no Gmail, imap.gmail.com).");
        }
        if (nova.Porta <= 0 || nova.Porta > 65535)
        {
            return Resultado.Invalido("Informe uma porta entre 1 e 65535 (no Gmail, 993).");
        }
        if (nova.Usuario == "" || nova.Usuario.Length > TamanhoMaximo)
        {
            return Resultado.Invalido("Informe o usuário da caixa (no Gmail, o próprio endereço).");
        }
        return Resultado.Ok();
    }

    /// <summary>local@dominio.tld, sem espaços e sem "+" na parte local (o "+" separa o código da rede).</summary>
    public static bool EnderecoValido(string endereco)
    {
        if (endereco == "" || endereco.Length > TamanhoMaximo || endereco.Any(char.IsWhiteSpace))
        {
            return false;
        }
        int arroba = endereco.IndexOf('@');
        if (arroba <= 0 || arroba != endereco.LastIndexOf('@'))
        {
            return false;
        }
        string local = endereco.Substring(0, arroba);
        string dominio = endereco.Substring(arroba + 1);
        if (local.Contains('+'))
        {
            return false;
        }
        if (!dominio.Contains('.') || dominio.StartsWith('.') || dominio.EndsWith('.'))
        {
            return false;
        }
        return true;
    }

    /// <summary>De 32 a 200 letras, números, "-" ou "_" (o Gerar token da tela faz 48 caracteres hexadecimais).</summary>
    public static bool TokenValido(string token)
    {
        if (token.Length < TamanhoMinimoToken || token.Length > TamanhoMaximo)
        {
            return false;
        }
        return token.All(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_');
    }
}
