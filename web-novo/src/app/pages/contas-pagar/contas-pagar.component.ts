import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, ParamMap } from '@angular/router';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { FORMAS_FILTRO, classeDaConta, filtroPadraoContas, lerFiltroContas, salvarFiltroContas, textoDaConta } from '../../core/filtro-contas';
import { totalDePaginas } from '../../core/filtro-falhas';
import { Ordenacao, alternarOrdenacao, parametroOrdem } from '../../core/ordenacao';
import { TAMANHOS_PAGINA_API, lerTamanhoPagina, salvarTamanhoPagina } from '../../core/paginacao';
import { PrevisioService } from '../../core/previsio.service';
import { ContaPagar, Empresa, FiltroContas } from '../../core/previsio.models';
import { SessaoService } from '../../core/sessao.service';
import { BuscaComponent } from '../../shared/busca/busca.component';
import { CarregandoDirective } from '../../shared/carregando.directive';
import { ColunaOrdenavelComponent } from '../../shared/coluna-ordenavel/coluna-ordenavel.component';
import { ExportarComponent } from '../../shared/exportar/exportar.component';
import { PaginacaoComponent } from '../../shared/paginacao/paginacao.component';
import { SincronizarBlingComponent } from '../../shared/sincronizar-bling/sincronizar-bling.component';
import { ErpService, comErp } from '../../core/erp.service';
import { BpoService, empresasDoClienteFinal } from '../../core/bpo.service';
import { SeletorClienteFinalComponent } from '../../shared/seletor-cliente-final/seletor-cliente-final.component';

const DATA_ISO = /^\d{4}-\d{2}-\d{2}$/;

/** Opção de um select de filtro. */
interface Opcao {
  valor: string;
  texto: string;
}

/** Botão que disparou o carregamento da lista, para o spinner aparecer só nele. */
type AcaoLista = 'filtrar' | 'limpar' | 'atualizar' | 'pagina' | null;

/**
 * Tudo o que a sincronização trouxe do Bling: as contas lançadas pelo Previsio e as lançadas à mão,
 * com fornecedor, situação e origem. O último filtro usado fica guardado neste navegador.
 */
@Component({
  selector: 'app-contas-pagar',
  imports: [FormsModule, CurrencyPipe, DatePipe, CarregandoDirective, PaginacaoComponent, BuscaComponent, ColunaOrdenavelComponent, ExportarComponent, SincronizarBlingComponent, SeletorClienteFinalComponent],
  templateUrl: './contas-pagar.component.html'
})
export class ContasPagarComponent {
  /** Nome do ERP da rede nos textos (vem da API). */
  protected readonly erp = inject(ErpService).nome;
  /** Texto de opção com a marca {erp} trocada pelo nome do ERP. */
  protected readonly comErp = comErp;

  private readonly previsio = inject(PrevisioService);
  private readonly sessao = inject(SessaoService);
  protected readonly bpo = inject(BpoService);

  readonly situacoes: Opcao[] = [
    { valor: 'Abertas', texto: 'Em aberto (inclui vencidas)' },
    { valor: 'Vencidas', texto: 'Só as vencidas' },
    { valor: 'Pagas', texto: 'Pagas' },
    { valor: 'Canceladas', texto: 'Canceladas ou devolvidas' },
    { valor: 'Todas', texto: 'Todas' }
  ];

  readonly origens: Opcao[] = [
    { valor: '', texto: 'Todas' },
    { valor: 'Previsio', texto: 'Notas lidas pelo Previsio' },
    { valor: 'Erp', texto: 'Lançadas direto no {erp}' }
  ];

  readonly formas: Opcao[] = FORMAS_FILTRO;

  readonly empresas = signal<Empresa[]>([]);
  /** Só as empresas do cliente final escolhido pelo BPO (rede comum: todas). */
  readonly empresasVisiveis = computed(() => empresasDoClienteFinal(this.empresas(), this.bpo.escolhido()));

  // Filtros
  readonly empresaId = signal<number | null>(null);
  readonly situacao = signal('Abertas');
  readonly origem = signal('');
  // Grupo da forma de pagamento, 'precisa-pagar' ou 'sai-sozinho'
  readonly forma = signal('');
  readonly de = signal('');
  readonly ate = signal('');
  readonly busca = signal('');
  // Vem do card "Saídas por categoria" do painel; não fica guardado no navegador
  readonly categoria = signal('');
  readonly pagina = signal(1);
  readonly ordenacao = signal<Ordenacao | null>({ coluna: 'vencimento', decrescente: false });

  readonly contas = signal<ContaPagar[]>([]);
  readonly total = signal(0);
  readonly valorTotal = signal(0);
  readonly tamanhoPagina = signal(lerTamanhoPagina('contas-pagar'));
  readonly tamanhosPagina = TAMANHOS_PAGINA_API;
  readonly sincronizadaEm = signal<string | null>(null);
  readonly diasPassados = signal(30);
  readonly diasFuturos = signal(90);
  readonly carregando = signal(false);
  readonly acaoLista = signal<AcaoLista>(null);
  readonly carregada = signal(false);
  readonly erro = signal('');
  // Andamento, fim ou recusa do "Sincronizar com o Bling"
  readonly avisoSincronizacao = signal<{ tipo: 'info' | 'sucesso' | 'erro'; texto: string } | null>(null);

  readonly totalPaginas = computed(() => totalDePaginas(this.total(), this.tamanhoPagina()));

  // Filtros da lista mostrada: a exportação usa estes, não o que ainda está sendo digitado
  private filtroAplicado: FiltroContas = {};
  readonly exportar = () => this.previsio.exportarContasFiltradas(this.filtroAplicado);

  constructor() {
    this.aplicar(lerFiltroContas(this.sessao.clienteId(), new Date()));
    this.aplicarDoEndereco(inject(ActivatedRoute).snapshot.queryParamMap);
    this.previsio.listarEmpresas().subscribe({
      next: empresas => this.empresas.set(empresas),
      error: () => this.empresas.set([])
    });
    this.carregar();
    // BPO: trocou o cliente final (aqui ou em outra tela), volta para a primeira página só com as empresas dele
    let primeira = true;
    effect(() => {
      this.bpo.escolhido();
      if (primeira) {
        primeira = false;
        return;
      }
      untracked(() => this.trocarClienteFinal());
    });
  }

  private trocarClienteFinal(): void {
    const empresaId = this.empresaId();
    if (empresaId !== null && !this.empresasVisiveis().some(empresa => empresa.id === empresaId)) {
      this.empresaId.set(null);
    }
    this.acaoLista.set('filtrar');
    this.pagina.set(1);
    this.carregar();
  }

  classe(conta: ContaPagar): string {
    return classeDaConta(conta);
  }

  texto(conta: ContaPagar): string {
    return textoDaConta(conta);
  }

  filtrar(): void {
    this.acaoLista.set('filtrar');
    this.pagina.set(1);
    this.carregar();
  }

  /** Volta para o filtro padrão: em aberto, vencendo até daqui a 30 dias. */
  limpar(): void {
    this.acaoLista.set('limpar');
    this.aplicar(filtroPadraoContas(new Date()));
    this.busca.set('');
    this.categoria.set('');
    this.pagina.set(1);
    this.carregar();
  }

  tirarCategoria(): void {
    this.categoria.set('');
    this.acaoLista.set('filtrar');
    this.pagina.set(1);
    this.carregar();
  }

  ordenarPor(coluna: string): void {
    this.ordenacao.set(alternarOrdenacao(this.ordenacao(), coluna));
    this.pagina.set(1);
    this.carregar();
  }

  /** "Por página": guarda a escolha neste navegador e volta para a primeira página. */
  trocarTamanho(tamanho: number): void {
    this.tamanhoPagina.set(tamanho);
    salvarTamanhoPagina('contas-pagar', tamanho);
    this.acaoLista.set('pagina');
    this.pagina.set(1);
    this.carregar();
  }

  irParaPagina(pagina: number): void {
    // Mesma página: acontece logo depois de trocar o "Por página" (que já recarregou)
    if (pagina < 1 || pagina > this.totalPaginas() || pagina === this.pagina()) {
      return;
    }
    this.acaoLista.set('pagina');
    this.pagina.set(pagina);
    this.carregar();
  }

  carregar(): void {
    if (this.de() && this.ate() && this.ate() < this.de()) {
      this.erro.set('A data final deve ser igual ou posterior à inicial.');
      return;
    }

    const filtro: FiltroContas = {
      empresaId: this.empresaId(),
      situacao: this.situacao(),
      origem: this.origem(),
      forma: this.forma(),
      de: this.de(),
      ate: this.ate(),
      busca: this.busca(),
      categoria: this.categoria(),
      ordem: parametroOrdem(this.ordenacao()),
      pagina: this.pagina(),
      tamanho: this.tamanhoPagina(),
      clienteFinalId: this.bpo.escolhido()
    };
    this.filtroAplicado = filtro;
    salvarFiltroContas(this.sessao.clienteId(), filtro, new Date());

    this.carregando.set(true);
    this.erro.set('');
    this.previsio.obterContasPagar(filtro).subscribe({
      next: resposta => {
        this.contas.set(resposta.itens);
        this.total.set(resposta.total);
        this.valorTotal.set(resposta.valorTotal);
        this.tamanhoPagina.set(resposta.tamanhoPagina);
        this.sincronizadaEm.set(resposta.sincronizadaEm);
        this.diasPassados.set(resposta.diasPassados);
        this.diasFuturos.set(resposta.diasFuturos);
        this.carregando.set(false);
        this.carregada.set(true);
      },
      error: () => {
        this.erro.set('Não foi possível carregar as contas a pagar.');
        this.carregando.set(false);
      }
    });
  }

  /**
   * Filtro que veio no endereço (atalho do Painel ou link do e-mail de vencimentos):
   * categoria, forma de pagamento, situação (Abertas, Vencidas...) e período de vencimento. Sem nada disso,
   * vale o filtro guardado.
   */
  private aplicarDoEndereco(parametros: ParamMap): void {
    const categoria = (parametros.get('categoria') ?? '').trim();
    const forma = parametros.get('forma') ?? '';
    const formaValida = forma !== '' && this.formas.some(f => f.valor === forma);
    const situacao = parametros.get('situacao') ?? '';
    const situacaoValida = this.situacoes.some(s => s.valor === situacao);
    const de = parametros.get('de') ?? '';
    const ate = parametros.get('ate') ?? '';
    const periodoValido = DATA_ISO.test(de) && DATA_ISO.test(ate);
    if (categoria === '' && !formaValida && !situacaoValida && !periodoValido) {
      return;
    }
    // Link: começa só com o que veio nele (origem e forma em "Todas")
    this.categoria.set(categoria);
    this.forma.set(formaValida ? forma : '');
    this.situacao.set(situacaoValida ? situacao : 'Abertas');
    const empresa = Number(parametros.get('empresaId'));
    this.empresaId.set(Number.isInteger(empresa) && empresa > 0 ? empresa : null);
    this.origem.set('');
    if (periodoValido) {
      this.de.set(de);
      this.ate.set(ate);
    } else if (situacao === 'Vencidas') {
      // Todas as vencidas, de qualquer data
      this.de.set('');
      this.ate.set('');
    }
  }

  private aplicar(filtro: FiltroContas): void {
    this.empresaId.set(filtro.empresaId ?? null);
    this.situacao.set(filtro.situacao || 'Abertas');
    this.origem.set(filtro.origem ?? '');
    this.forma.set(filtro.forma ?? '');
    this.de.set(filtro.de ?? '');
    this.ate.set(filtro.ate ?? '');
  }
}
