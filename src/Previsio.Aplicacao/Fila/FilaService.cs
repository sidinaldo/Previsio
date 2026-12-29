using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Previsio.Aplicacao.Avisos;
using Previsio.Aplicacao.Bpo;
using Previsio.Aplicacao.Clientes;
using Previsio.Aplicacao.Comum;
using Previsio.Aplicacao.Dtos;
using Previsio.Aplicacao.Resumos;
using Previsio.Aplicacao.Vencimentos;
using Previsio.Core.Abstracoes;
using Previsio.Core.Contratos;
using Previsio.Core.Entidades;

namespace Previsio.Aplicacao.Fila;

/// <summary>
/// Fila do dia da equipe do BPO: junta, em ordem, o que precisa de alguém. Nada é marcado como feito à mão:
/// o item sai quando o problema some. Quem só vê a carteira recebe só os clientes finais dela (filtro
/// global do banco). Dá para adiar um item até uma data, com o motivo; vale para a equipe toda.
/// </summary>
public class FilaService
{
    public const int MaximoDiasAdiamento = 90;
    public const int TamanhoMaximoMotivo = 200;
    public const string MensagemData = "Escolha uma data de amanhã até daqui a 90 dias.";
    public const string MensagemMotivo = "Escreva o motivo, com até 200 letras.";
    public const string MensagemForaDaFila = "Esta pendência já saiu da fila. Atualize a tela.";

    private readonly IRepositorio<Cliente> _clientes;
    private readonly IRepositorio<Empresa> _empresas;
    private readonly IRepositorio<Aviso> _avisos;
    private readonly IRepositorio<NotaFiscal> _notas;
    private readonly IRepositorio<ContaPagarSincronizada> _contas;
    private readonly IRepositorio<AdiamentoFila> _adiamentos;
    private readonly IRepositorio<Usuario> _usuarios;
    private readonly AvisosService _servicoAvisos;
    private readonly TimeProvider _relogio;

    public FilaService(
        IRepositorio<Cliente> clientes,
        IRepositorio<Empresa> empresas,
        IRepositorio<Aviso> avisos,
        IRepositorio<NotaFiscal> notas,
        IRepositorio<ContaPagarSincronizada> contas,
        IRepositorio<AdiamentoFila> adiamentos,
        IRepositorio<Usuario> usuarios,
        AvisosService servicoAvisos,
        TimeProvider relogio)
    {
        _clientes = clientes;
        _empresas = empresas;
        _avisos = avisos;
        _notas = notas;
        _contas = contas;
        _adiamentos = adiamentos;
        _usuarios = usuarios;
        _servicoAvisos = servicoAvisos;
        _relogio = relogio;
    }

    /// <summary>clienteFinalId: nulo = todos; 0 = o que está sem cliente final.</summary>
    public async Task<Resultado<FilaDto>> ObterAsync(int clienteId, int? clienteFinalId, CancellationToken cancelamento)
    {
        Cliente? bpo = await _clientes.ConsultarSomenteLeitura().FirstOrDefaultAsync(c => c.Id == clienteId, cancelamento);
        if (bpo == null)
        {
            return Resultado<FilaDto>.NaoEncontrado(ClientesService.MensagemNaoEncontrado);
        }
        if (!bpo.EhBpo)
        {
            return Resultado<FilaDto>.Invalido(ClientesFinaisService.MensagemNaoBpo);
        }

        List<Empresa> empresas = await EmpresasAsync(clienteId, cancelamento);
        List<PendenciaFila> pendencias = await PendenciasAsync(bpo, empresas, cancelamento);
        if (clienteFinalId.HasValue)
        {
            HashSet<int> doFiltro = FiltroClienteFinal.Empresas(empresas.AsQueryable(), clienteFinalId).Select(e => e.Id).ToHashSet();
            pendencias = pendencias.Where(p => p.EmpresaId.HasValue && doFiltro.Contains(p.EmpresaId.Value)).ToList();
        }

        DateTime hoje = Hoje();
        List<AdiamentoFila> validos = await _adiamentos.ConsultarSomenteLeitura()
            .Where(a => a.ClienteId == clienteId && a.Ate > hoje)
            .ToListAsync(cancelamento);
        Dictionary<string, AdiamentoFila> adiamentos = validos.ToDictionary(a => a.Chave);
        Dictionary<int, Empresa> porId = empresas.ToDictionary(e => e.Id);

        var naFila = new List<PendenciaFila>();
        var adiadas = new List<PendenciaFila>();
        foreach (PendenciaFila pendencia in pendencias)
        {
            if (Adiamento(pendencia, adiamentos) == null)
            {
                naFila.Add(pendencia);
            }
            else
            {
                adiadas.Add(pendencia);
            }
        }

        var fila = new FilaDto();
        fila.Itens = Itens(naFila, porId, hoje, bpo.FilaDiasContas);
        // As contas adiadas juntas (mesma data, motivo e pessoa) aparecem juntas
        foreach (var grupo in adiadas
            .GroupBy(p => new { adiamentos[p.Chave].Ate, adiamentos[p.Chave].Motivo, adiamentos[p.Chave].Por })
            .OrderBy(g => g.Key.Ate))
        {
            foreach (ItemFilaDto item in Itens(grupo.ToList(), porId, hoje, bpo.FilaDiasContas))
            {
                item.AdiadoAte = grupo.Key.Ate;
                item.Motivo = grupo.Key.Motivo;
                item.AdiadoPor = grupo.Key.Por;
                fila.Adiados.Add(item);
            }
        }
        return Resultado<FilaDto>.Ok(fila);
    }

    /// <summary>
    /// Tira da fila até a data. Só vale para o que está na fila de quem pede: uma chave de outro cliente
    /// final, fora da carteira, não é encontrada.
    /// </summary>
    public async Task<Resultado<bool>> AdiarAsync(int clienteId, int? usuarioId, AdiarFilaDto dados, CancellationToken cancelamento)
    {
        DateTime hoje = Hoje();
        if (!dados.Ate.HasValue || dados.Ate.Value.Date <= hoje || dados.Ate.Value.Date > hoje.AddDays(MaximoDiasAdiamento))
        {
            return Resultado<bool>.Invalido(MensagemData);
        }
        string motivo = (dados.Motivo ?? "").Trim();
        if (motivo == "" || motivo.Length > TamanhoMaximoMotivo)
        {
            return Resultado<bool>.Invalido(MensagemMotivo);
        }

        Resultado<FilaDto> fila = await ObterAsync(clienteId, null, cancelamento);
        if (fila.Tipo == TipoResultado.NaoEncontrado)
        {
            return Resultado<bool>.NaoEncontrado(fila.Mensagem);
        }
        if (!fila.Sucesso)
        {
            return Resultado<bool>.Invalido(fila.Mensagem!);
        }
        var pedidas = new HashSet<string>(dados.Chaves ?? new List<string>());
        // Chave e empresa do que está na fila (ou já adiado, para trocar a data)
        var encontradas = new Dictionary<string, int?>();
        foreach (ItemFilaDto item in fila.Valor!.Itens.Concat(fila.Valor.Adiados))
        {
            foreach (string chave in item.Chaves.Where(pedidas.Contains))
            {
                encontradas[chave] = item.EmpresaId;
            }
        }
        if (encontradas.Count == 0)
        {
            return Resultado<bool>.NaoEncontrado(MensagemForaDaFila);
        }

        string por = "";
        if (usuarioId.HasValue)
        {
            por = await _usuarios.ConsultarSomenteLeitura().Where(u => u.Id == usuarioId.Value).Select(u => u.Nome).FirstOrDefaultAsync(cancelamento) ?? "";
        }
        List<string> chaves = encontradas.Keys.ToList();
        List<AdiamentoFila> guardados = await _adiamentos.Consultar()
            .Where(a => a.ClienteId == clienteId && (chaves.Contains(a.Chave) || a.Ate <= hoje))
            .ToListAsync(cancelamento);
        foreach (AdiamentoFila vencido in guardados.Where(a => !encontradas.ContainsKey(a.Chave)))
        {
            _adiamentos.Remover(vencido);
        }
        foreach (KeyValuePair<string, int?> pendencia in encontradas)
        {
            AdiamentoFila? adiamento = guardados.FirstOrDefault(a => a.Chave == pendencia.Key);
            if (adiamento == null)
            {
                adiamento = new AdiamentoFila();
                adiamento.ClienteId = clienteId;
                adiamento.Chave = pendencia.Key;
                _adiamentos.Adicionar(adiamento);
            }
            adiamento.EmpresaId = pendencia.Value;
            adiamento.Ate = dados.Ate.Value.Date;
            adiamento.Motivo = motivo;
            adiamento.PorId = usuarioId;
            adiamento.Por = por;
            adiamento.CriadoEm = _relogio.GetUtcNow().UtcDateTime;
        }
        await _adiamentos.SalvarAsync(cancelamento);
        return Resultado<bool>.Ok(true);
    }

    /// <summary>Devolve para a fila antes da data (o filtro do banco só mostra os adiamentos da carteira).</summary>
    public async Task<Resultado<bool>> RetomarAsync(int clienteId, RetomarFilaDto dados, CancellationToken cancelamento)
    {
        List<string> chaves = dados.Chaves ?? new List<string>();
        List<AdiamentoFila> guardados = await _adiamentos.Consultar()
            .Where(a => a.ClienteId == clienteId && chaves.Contains(a.Chave))
            .ToListAsync(cancelamento);
        if (guardados.Count == 0)
        {
            return Resultado<bool>.NaoEncontrado(MensagemForaDaFila);
        }
        foreach (AdiamentoFila adiamento in guardados)
        {
            _adiamentos.Remover(adiamento);
        }
        await _adiamentos.SalvarAsync(cancelamento);
        return Resultado<bool>.Ok(true);
    }

    private DateTime Hoje()
    {
        return PeriodoTeste.HojeBrasil(_relogio.GetUtcNow().UtcDateTime);
    }

    private Task<List<Empresa>> EmpresasAsync(int clienteId, CancellationToken cancelamento)
    {
        return _empresas.ConsultarSomenteLeitura()
            .Include(e => e.ClienteFinal)
            .Where(e => e.ClienteId == clienteId)
            .ToListAsync(cancelamento);
    }

    private static AdiamentoFila? Adiamento(PendenciaFila pendencia, Dictionary<string, AdiamentoFila> adiamentos)
    {
        AdiamentoFila? adiamento;
        if (!adiamentos.TryGetValue(pendencia.Chave, out adiamento))
        {
            return null;
        }
        // Foi resolvido e aconteceu de novo depois do adiamento: volta para a fila
        if (pendencia.AbertaEm.HasValue && pendencia.AbertaEm.Value > adiamento.CriadoEm)
        {
            return null;
        }
        return adiamento;
    }

    private async Task<List<PendenciaFila>> PendenciasAsync(Cliente bpo, List<Empresa> empresas, CancellationToken cancelamento)
    {
        List<PendenciaFila> pendencias = await DosAvisosAsync(bpo.Id, cancelamento);
        List<Empresa> ativas = empresas.Where(e => e.Ativo).ToList();
        pendencias.AddRange(await DasContasAsync(ativas.Select(e => e.Id).ToList(), bpo.FilaDiasContas, cancelamento));
        pendencias.AddRange(DosCertificados(ativas, bpo.FilaDiasCertificado));
        return pendencias.Where(p => ConfiguracaoFilaService.Ligado(bpo, p.Tipo)).ToList();
    }

    /// <summary>As mesmas regras do sininho, atualizadas agora. As contas vencidas vêm das próprias contas.</summary>
    private async Task<List<PendenciaFila>> DosAvisosAsync(int clienteId, CancellationToken cancelamento)
    {
        await _servicoAvisos.AtualizarAsync(clienteId, cancelamento);
        List<Aviso> avisos = await _avisos.ConsultarSomenteLeitura()
            .Where(a => a.ClienteId == clienteId && a.ResolvidoEm == null && a.Tipo != TipoAviso.ContasVencidas)
            .ToListAsync(cancelamento);
        List<int> idsDasNotas = avisos.Where(a => a.NotaFiscalId.HasValue).Select(a => a.NotaFiscalId!.Value).ToList();
        var notas = await _notas.ConsultarSomenteLeitura()
            .Where(n => n.ClienteId == clienteId && idsDasNotas.Contains(n.Id))
            .Select(n => new { n.Id, n.Numero, n.ValorTotal, n.RecebidaEm })
            .ToDictionaryAsync(n => n.Id, cancelamento);

        var pendencias = new List<PendenciaFila>();
        foreach (Aviso aviso in avisos)
        {
            var pendencia = new PendenciaFila();
            pendencia.Tipo = TipoItemFila.Conexoes;
            if (aviso.Tipo == TipoAviso.NotaComProblema)
            {
                pendencia.Tipo = TipoItemFila.Notas;
            }
            pendencia.Chave = aviso.Chave;
            pendencia.EmpresaId = aviso.EmpresaId;
            pendencia.Data = aviso.CriadoEm;
            pendencia.AbertaEm = aviso.CriadoEm;
            pendencia.Titulo = aviso.Titulo;
            pendencia.Detalhe = aviso.Mensagem;
            pendencia.Link = aviso.Link;
            if (aviso.NotaFiscalId.HasValue && notas.ContainsKey(aviso.NotaFiscalId.Value))
            {
                var nota = notas[aviso.NotaFiscalId.Value];
                pendencia.Data = nota.RecebidaEm;
                pendencia.Valor = nota.ValorTotal;
                pendencia.Link = aviso.Link + "?busca=" + Uri.EscapeDataString(nota.Numero);
            }
            pendencias.Add(pendencia);
        }
        return pendencias;
    }

    private async Task<List<PendenciaFila>> DasContasAsync(List<int> empresas, int diasContas, CancellationToken cancelamento)
    {
        DateTime hoje = Hoje();
        DateTime ate = hoje.AddDays(diasContas);
        var contas = await ContasEmAberto.Das(_contas.ConsultarSomenteLeitura(), empresas)
            .Where(c => c.Vencimento <= ate)
            .Select(c => new { c.EmpresaId, c.ErpId, c.Vencimento, c.Valor })
            .ToListAsync(cancelamento);

        var pendencias = new List<PendenciaFila>();
        foreach (var conta in contas)
        {
            var pendencia = new PendenciaFila();
            if (conta.Vencimento.Date < hoje)
            {
                pendencia.Tipo = TipoItemFila.ContasVencidas;
            }
            else if (conta.Vencimento.Date == hoje)
            {
                pendencia.Tipo = TipoItemFila.ContasHoje;
            }
            else
            {
                pendencia.Tipo = TipoItemFila.ContasProximas;
            }
            pendencia.Chave = "conta:" + conta.EmpresaId + ":" + conta.ErpId;
            pendencia.EmpresaId = conta.EmpresaId;
            pendencia.Data = conta.Vencimento.Date;
            pendencia.Valor = conta.Valor;
            pendencias.Add(pendencia);
        }
        return pendencias;
    }

    /// <summary>Certificado A1 que ainda vale e vence em até N dias (o vencido já vem no aviso da SEFAZ).</summary>
    private List<PendenciaFila> DosCertificados(List<Empresa> empresas, int dias)
    {
        DateTime agora = _relogio.GetUtcNow().UtcDateTime;
        DateTime limite = agora.AddDays(dias);
        var pendencias = new List<PendenciaFila>();
        foreach (Empresa empresa in empresas)
        {
            if (!empresa.TemCertificado || !empresa.CertificadoValidoAte.HasValue
                || empresa.CertificadoValidoAte.Value < agora || empresa.CertificadoValidoAte.Value > limite)
            {
                continue;
            }
            string data = PeriodoTeste.HojeBrasil(empresa.CertificadoValidoAte.Value).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var pendencia = new PendenciaFila();
            pendencia.Tipo = TipoItemFila.CertificadoVencendo;
            pendencia.Chave = "certificado:" + empresa.Id + ":" + empresa.CertificadoValidoAte.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            pendencia.EmpresaId = empresa.Id;
            pendencia.Data = empresa.CertificadoValidoAte.Value;
            pendencia.Titulo = "Certificado A1 vence em " + data + ": " + empresa.Nome;
            pendencia.Detalhe = "Peça o certificado novo antes disso: sem ele, a busca de notas na SEFAZ para.";
            pendencia.Link = "/pages/empresas/" + empresa.Id;
            pendencias.Add(pendencia);
        }
        return pendencias;
    }

    /// <summary>Na ordem da fila, com as contas da mesma empresa e do mesmo tipo num item só.</summary>
    private static List<ItemFilaDto> Itens(List<PendenciaFila> pendencias, Dictionary<int, Empresa> empresas, DateTime hoje, int diasContas)
    {
        var itens = new List<ItemFilaDto>();
        var grupos = pendencias
            .GroupBy(p => new { p.Tipo, Chave = ChaveDoGrupo(p) })
            .Select(g => new { g.Key.Tipo, Data = g.Min(p => p.Data), Itens = g.ToList() })
            .OrderBy(g => g.Tipo)
            .ThenBy(g => g.Data)
            .ThenBy(g => g.Itens[0].Chave, StringComparer.Ordinal);
        foreach (var grupo in grupos)
        {
            PendenciaFila primeira = grupo.Itens[0];
            var item = new ItemFilaDto();
            item.Tipo = grupo.Tipo.ToString();
            item.EmpresaId = primeira.EmpresaId;
            item.Quantidade = grupo.Itens.Count;
            item.Chaves = grupo.Itens.Select(p => p.Chave).ToList();
            item.Valor = primeira.Valor;
            item.Titulo = primeira.Titulo;
            item.Detalhe = primeira.Detalhe;
            item.Link = primeira.Link;
            Empresa? empresa = null;
            if (primeira.EmpresaId.HasValue && empresas.TryGetValue(primeira.EmpresaId.Value, out empresa) && empresa.ClienteFinal != null)
            {
                item.ClienteFinalId = empresa.ClienteFinalId;
                item.ClienteFinalNome = empresa.ClienteFinal.Nome;
            }
            if (primeira.EhConta && empresa != null)
            {
                PreencherContas(item, grupo.Tipo, empresa, grupo.Data, grupo.Itens, hoje, diasContas);
            }
            itens.Add(item);
        }
        return itens;
    }

    private static string ChaveDoGrupo(PendenciaFila pendencia)
    {
        if (pendencia.EhConta)
        {
            return "contas:" + pendencia.EmpresaId;
        }
        return pendencia.Chave;
    }

    private static void PreencherContas(
        ItemFilaDto item, TipoItemFila tipo, Empresa empresa, DateTime primeira, List<PendenciaFila> contas, DateTime hoje, int diasContas)
    {
        decimal total = contas.Sum(c => c.Valor ?? 0m);
        item.Valor = total;
        string quantas = contas.Count + " contas";
        string verbo = "vencem";
        if (contas.Count == 1)
        {
            quantas = "1 conta";
            verbo = "vence";
        }
        string link = "/pages/contas-pagar?empresaId=" + empresa.Id;
        if (tipo == TipoItemFila.ContasVencidas)
        {
            string vencidas = " vencidas: ";
            if (contas.Count == 1)
            {
                vencidas = " vencida: ";
            }
            item.Titulo = quantas + vencidas + empresa.Nome;
            item.Detalhe = "A mais antiga venceu em " + primeira.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + ". Pague ou dê baixa no "
                + NomeErp.De(empresa.Erp) + ".";
            item.Link = link + "&situacao=Vencidas";
            return;
        }
        if (tipo == TipoItemFila.ContasHoje)
        {
            item.Titulo = quantas + " " + verbo + " hoje: " + empresa.Nome;
            item.Link = link + Periodo(hoje, hoje);
            return;
        }
        item.Titulo = quantas + " " + verbo + " até " + hoje.AddDays(diasContas).ToString("dd/MM", CultureInfo.InvariantCulture) + ": " + empresa.Nome;
        item.Link = link + Periodo(hoje.AddDays(1), hoje.AddDays(diasContas));
    }

    private static string Periodo(DateTime de, DateTime ate)
    {
        return "&situacao=Abertas&de=" + de.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            + "&ate=" + ate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
