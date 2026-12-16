import { Component, DestroyRef, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { aguardarFimDoJob } from '../../core/aguardar-job';
import { classeDaSituacao, descricaoDaSituacao } from '../../core/filtro-notas';
import { totalDePaginas } from '../../core/filtro-falhas';
import { mensagemComMotivo } from '../../core/mensagem-erro';
import { TAMANHOS_PAGINA_API, lerTamanhoPagina, salvarTamanhoPagina } from '../../core/paginacao';
import { PrevisioService } from '../../core/previsio.service';
import { Empresa, FiltroNotas, NotaRecebida, SITUACAO_PENDENTES, SITUACOES_COM_PROBLEMA } from '../../core/previsio.models';
import { SessaoService } from '../../core/sessao.service';
import { CarregandoDirective } from '../../shared/carregando.directive';
import { MenuAcoesComponent } from '../../shared/menu-acoes/menu-acoes.component';
import { ResolucaoManualComponent } from '../../shared/resolucao-manual/resolucao-manual.component';
import { PaginacaoComponent } from '../../shared/paginacao/paginacao.component';
import { BuscaComponent } from '../../shared/busca/busca.component';
import { ColunaOrdenavelComponent } from '../../shared/coluna-ordenavel/coluna-ordenavel.component';
import { ExportarComponent } from '../../shared/exportar/exportar.component';
import { Ordenacao, alternarOrdenacao, parametroOrdem } from '../../core/ordenacao';
import { ErpService, comErp } from '../../core/erp.service';
import { BpoService, empresasDoClienteFinal } from '../../core/bpo.service';
import { SeletorClienteFinalComponent } from '../../shared/seletor-cliente-final/seletor-cliente-final.component';

/** Opção do filtro de situação. */
interface OpcaoSituacao {
  valor: string;
  texto: string;
}

/** Botão que disparou o carregamento da lista, para o spinner aparecer só nele. */
type AcaoLista = 'filtrar' | 'limpar' | 'anterior' | 'proxima' | 'atualizar' | null;

/**
 * Todas as notas lidas do e-mail, lançadas no Bling ou não, da mais recente para a mais antiga.
 * A linha abre o detalhe com as parcelas e a conta a pagar criada no Bling para cada uma.
 */
@Component({
  selector: 'app-notas-recebidas',
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe, MenuAcoesComponent, ResolucaoManualComponent, CarregandoDirective, PaginacaoComponent, BuscaComponent, ColunaOrdenavelComponent, ExportarComponent, SeletorClienteFinalComponent],
  templateUrl: './notas-recebidas.component.html'
})
export class NotasRecebidasComponent {
  /** Nome do ERP da rede nos textos (vem da API). */
  protected readonly erp = inject(ErpService).nome;

  private readonly previsio = inject(PrevisioService);
  protected readonly bpo = inject(BpoService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly rota = inject(ActivatedRoute);

  // Rodar a leitura de e-mails na hora é só do admin (o job passa por todos os clientes)
  readonly ehAdmin = inject(SessaoService).ehAdmin;
  /** Usuário de cliente final de BPO: só consulta, sem as ações da nota. */
  readonly somenteConsulta = inject(SessaoService).somenteConsulta;

  readonly situacoes: OpcaoSituacao[] = [
    { valor: '', texto: 'Todas' },
    { valor: 'Lancada', texto: 'Lançadas no {erp}' },
    { valor: 'LancadaManualmente', texto: 'Lançadas manualmente no {erp}' },
    { valor: SITUACAO_PENDENTES, texto: 'Pendentes (todas as não lançadas)' },
    { valor: 'Recebida', texto: descricaoDaSituacao('Recebida') },
    { valor: 'Erro', texto: descricaoDaSituacao('Erro') },
    { valor: 'EmpresaNaoEncontrada', texto: descricaoDaSituacao('EmpresaNaoEncontrada') },
    { valor: 'BlingDesconectado', texto: descricaoDaSituacao('BlingDesconectado') },
    { valor: 'SemParcelas', texto: descricaoDaSituacao('SemParcelas') },
    { valor: 'CanceladaNaSefaz', texto: descricaoDaSituacao('CanceladaNaSefaz') }
  ];

  readonly empresas = signal<Empresa[]>([]);
  /** Só as empresas do cliente final escolhido pelo BPO (rede comum: todas). */
  readonly empresasVisiveis = computed(() => empresasDoClienteFinal(this.empresas(), this.bpo.escolhido()));

  // Filtros
  readonly empresaId = signal<number | null>(null);
  readonly situacao = signal('');
  readonly de = signal('');
  readonly ate = signal('');
  readonly busca = signal('');
  readonly pagina = signal(1);
  // Começa como a API ordena sem escolha: da recebida mais recente para a mais antiga
  readonly ordenacao = signal<Ordenacao | null>({ coluna: 'recebida', decrescente: true });

  readonly notas = signal<NotaRecebida[]>([]);
  readonly total = signal(0);
  readonly tamanhoPagina = signal(lerTamanhoPagina('notas-recebidas'));
  readonly tamanhosPagina = TAMANHOS_PAGINA_API;
  readonly carregando = signal(false);
  readonly acaoLista = signal<AcaoLista>(null);
  readonly carregada = signal(false);
  readonly erro = signal('');
  readonly mensagem = signal('');
  // Leitura dos e-mails rodando: o botão fica desabilitado até ela terminar
  readonly buscandoEmails = signal(false);

  // Linha com o detalhe aberto
  readonly abertaId = signal<number | null>(null);

  // Nota com a confirmação de "lançada manualmente no Bling" aberta
  readonly resolvendoId = signal<number | null>(null);

  // Nota sendo enviada para um novo lançamento
  readonly reprocessandoId = signal<number | null>(null);

  readonly totalPaginas = computed(() => totalDePaginas(this.total(), this.tamanhoPagina()));

  // Filtros da lista mostrada: a exportação usa estes, não o que ainda está sendo digitado
  private filtroAplicado: FiltroNotas = {};
  readonly exportar = () => this.previsio.exportarNotas(this.filtroAplicado);

  constructor() {
    // Link de outra tela já com a busca (ex.: "Ver a nota" em E-mails ignorados)
    const buscaDoLink = this.rota.snapshot.queryParamMap.get('busca');
    if (buscaDoLink) {
      this.busca.set(buscaDoLink);
    }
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

  descricao(status: string): string {
    return comErp(descricaoDaSituacao(status));
  }

  /** Texto de opção com a marca {erp} trocada pelo nome do ERP. */
  protected readonly comErp = comErp;

  classe(status: string): string {
    return classeDaSituacao(status);
  }

  estaLancada(nota: NotaRecebida): boolean {
    return nota.status === 'Lancada';
  }

  // Mesmas regras da tela de notas pendentes
  temFalhas(nota: NotaRecebida): boolean {
    return nota.status === 'Erro' || nota.status === 'BlingDesconectado';
  }

  /** Notas com problema podem ser marcadas como lançadas manualmente no Bling. */
  podeMarcarManual(nota: NotaRecebida): boolean {
    return SITUACOES_COM_PROBLEMA.includes(nota.status);
  }

  abrirResolucao(nota: NotaRecebida): void {
    this.resolvendoId.set(nota.id);
  }

  fecharResolucao(): void {
    this.resolvendoId.set(null);
  }

  aoResolver(nota: NotaRecebida): void {
    this.resolvendoId.set(null);
    this.erro.set('');
    this.mensagem.set(`NF ${nota.numero} marcada como lançada manualmente no ${this.erp()}.`);
    this.carregar();
  }

  podeReprocessar(nota: NotaRecebida): boolean {
    return nota.status === 'Erro' || nota.status === 'BlingDesconectado' || nota.status === 'Recebida';
  }

  formatarCnpj(cnpj: string): string {
    if (!cnpj || cnpj.length !== 14) {
      return cnpj;
    }
    return cnpj.substring(0, 2) + '.' + cnpj.substring(2, 5) + '.' + cnpj.substring(5, 8) + '/'
      + cnpj.substring(8, 12) + '-' + cnpj.substring(12, 14);
  }

  filtrar(): void {
    this.acaoLista.set('filtrar');
    this.pagina.set(1);
    this.carregar();
  }

  limpar(): void {
    this.acaoLista.set('limpar');
    this.empresaId.set(null);
    this.situacao.set('');
    this.de.set('');
    this.ate.set('');
    this.busca.set('');
    this.pagina.set(1);
    this.carregar();
  }

  /** Clique no cabeçalho: ordena pela coluna (a API ordena todas as páginas) e volta para a primeira. */
  ordenarPor(coluna: string): void {
    this.ordenacao.set(alternarOrdenacao(this.ordenacao(), coluna));
    this.pagina.set(1);
    this.carregar();
  }

  /** "Por página": guarda a escolha neste navegador e volta para a primeira página. */
  trocarTamanho(tamanho: number): void {
    this.tamanhoPagina.set(tamanho);
    salvarTamanhoPagina('notas-recebidas', tamanho);
    this.pagina.set(1);
    this.carregar();
  }

  irParaPagina(pagina: number): void {
    // Mesma página: acontece logo depois de trocar o "Por página" (que já recarregou)
    if (pagina < 1 || pagina > this.totalPaginas() || pagina === this.pagina()) {
      return;
    }
    if (pagina > this.pagina()) {
      this.acaoLista.set('proxima');
    } else {
      this.acaoLista.set('anterior');
    }
    this.pagina.set(pagina);
    this.carregar();
  }

  alternarDetalhes(nota: NotaRecebida): void {
    if (this.abertaId() === nota.id) {
      this.abertaId.set(null);
    } else {
      this.abertaId.set(nota.id);
    }
  }

  reprocessar(nota: NotaRecebida): void {
    this.erro.set('');
    this.reprocessandoId.set(nota.id);
    this.previsio.reprocessarNota(nota.id).subscribe({
      next: () => {
        this.reprocessandoId.set(null);
        this.mensagem.set(`NF ${nota.numero} enviada para lançamento.`);
        setTimeout(() => this.carregar(), 3000);
      },
      error: erro => {
        this.reprocessandoId.set(null);
        this.erro.set(mensagemComMotivo(erro, `Não foi possível reprocessar a NF ${nota.numero}`));
      }
    });
  }


  /** Roda a leitura dos e-mails e atualiza a lista sozinha quando ela termina. */
  buscarEmailsAgora(): void {
    this.erro.set('');
    this.buscandoEmails.set(true);
    this.mensagem.set('Buscando os e-mails... a lista atualiza sozinha quando terminar.');
    this.previsio.executarJob('leitura-email').pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.esperarLeitura(),
      error: () => {
        this.buscandoEmails.set(false);
        this.mensagem.set('');
        this.erro.set('Não foi possível iniciar a leitura dos e-mails.');
      }
    });
  }

  private esperarLeitura(): void {
    aguardarFimDoJob(() => this.previsio.situacaoJob('leitura-email'))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.buscandoEmails.set(false);
          this.mensagem.set(`Leitura dos e-mails concluída e lista atualizada. As notas novas são lançadas no ${this.erp()} em até 10 minutos.`);
          this.carregar();
        },
        error: () => {
          // Demorou demais (ou a API não respondeu): mostra o que já chegou
          this.buscandoEmails.set(false);
          this.mensagem.set('A leitura dos e-mails ainda não terminou. Clique em Atualizar em alguns instantes.');
          this.carregar();
        }
      });
  }

  carregar(): void {
    if (this.de() && this.ate() && this.ate() < this.de()) {
      this.erro.set('A data final deve ser igual ou posterior à inicial.');
      return;
    }

    const filtro: FiltroNotas = {
      empresaId: this.empresaId(),
      situacao: this.situacao(),
      de: this.de(),
      ate: this.ate(),
      busca: this.busca(),
      ordem: parametroOrdem(this.ordenacao()),
      pagina: this.pagina(),
      tamanho: this.tamanhoPagina(),
      clienteFinalId: this.bpo.escolhido()
    };
    this.filtroAplicado = filtro;

    this.carregando.set(true);
    this.erro.set('');
    this.abertaId.set(null);

    this.previsio.obterNotas(filtro).subscribe({
      next: resposta => {
        this.notas.set(resposta.itens);
        this.total.set(resposta.total);
        this.tamanhoPagina.set(resposta.tamanhoPagina);
        this.carregando.set(false);
        this.carregada.set(true);
      },
      error: () => {
        this.erro.set('Não foi possível carregar as notas.');
        this.carregando.set(false);
      }
    });
  }
}
