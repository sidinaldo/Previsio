import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, effect, inject, signal, untracked } from '@angular/core';

import { BpoService } from '../../../core/bpo.service';
import { mensagemDaApi } from '../../../core/mensagem-erro';
import { Dre, Empresa } from '../../../core/previsio.models';
import { PrevisioService } from '../../../core/previsio.service';
import { ExportarComponent } from '../../../shared/exportar/exportar.component';
import { SeletorClienteFinalComponent } from '../../../shared/seletor-cliente-final/seletor-cliente-final.component';
import { mesAtual } from '../periodo-relatorio';

/**
 * DRE simples pelo regime de vencimento: receitas recebidas − despesas pagas (por categoria) =
 * resultado, mês a mês, da rede e de cada empresa. A API decide o que entra (só contas quitadas)
 * e se há receitas (fluxo de caixa ligado); a tela só mostra.
 */
@Component({
  selector: 'app-dre',
  imports: [CurrencyPipe, DatePipe, ExportarComponent, SeletorClienteFinalComponent],
  templateUrl: './dre.component.html'
})
export class DreComponent {
  private readonly api = inject(PrevisioService);
  private readonly bpo = inject(BpoService);

  readonly de = signal(mesAtual().de);
  readonly ate = signal(mesAtual().ate);
  readonly empresaId = signal<number | null>(null);
  readonly empresas = signal<Empresa[]>([]);

  readonly dre = signal<Dre | null>(null);
  readonly carregando = signal(false);
  readonly erro = signal('');

  readonly exportar = () => this.api.exportarDre(this.de(), this.ate(), this.empresaId(), this.bpo.escolhido());

  constructor() {
    this.api.listarEmpresas().subscribe({
      next: empresas => this.empresas.set(empresas.filter(e => e.ativo)),
      error: () => this.empresas.set([])
    });
    // Carrega de novo quando o BPO troca o cliente final
    effect(() => {
      this.bpo.escolhido();
      untracked(() => this.carregar());
    });
  }

  mudarDe(evento: Event): void {
    this.de.set((evento.target as HTMLInputElement).value);
  }

  mudarAte(evento: Event): void {
    this.ate.set((evento.target as HTMLInputElement).value);
  }

  mudarEmpresa(evento: Event): void {
    const valor = (evento.target as HTMLSelectElement).value;
    this.empresaId.set(valor === '' ? null : Number(valor));
    this.carregar();
  }

  carregar(): void {
    if (!this.de() || !this.ate()) {
      this.erro.set('Informe o período.');
      return;
    }
    this.erro.set('');
    this.carregando.set(true);
    this.api.obterDre(this.de(), this.ate(), this.empresaId(), this.bpo.escolhido()).subscribe({
      next: dre => {
        this.dre.set(dre);
        this.carregando.set(false);
      },
      error: erro => {
        this.erro.set(mensagemDaApi(erro, 'Não consegui montar o DRE.'));
        this.carregando.set(false);
      }
    });
  }
}
