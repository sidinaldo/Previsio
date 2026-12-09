import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';

import { BpoService } from '../../../core/bpo.service';
import { mensagemDaApi } from '../../../core/mensagem-erro';
import { Empresa, MesRealizadoPrevisto, RealizadoPrevisto } from '../../../core/previsio.models';
import { PrevisioService } from '../../../core/previsio.service';
import { ExportarComponent } from '../../../shared/exportar/exportar.component';
import { SeletorClienteFinalComponent } from '../../../shared/seletor-cliente-final/seletor-cliente-final.component';
import { mesAtual } from '../periodo-relatorio';

/**
 * Realizado × previsto por mês e por categoria (regime de vencimento). O destaque de desvio acima
 * do limite da rede vem pronto da API; a tela só pinta.
 */
@Component({
  selector: 'app-realizado-previsto',
  imports: [CurrencyPipe, DatePipe, DecimalPipe, ExportarComponent, SeletorClienteFinalComponent],
  templateUrl: './realizado-previsto.component.html'
})
export class RealizadoPrevistoComponent {
  private readonly api = inject(PrevisioService);
  private readonly bpo = inject(BpoService);

  readonly de = signal(mesAtual().de);
  readonly ate = signal(mesAtual().ate);
  readonly empresaId = signal<number | null>(null);
  readonly empresas = signal<Empresa[]>([]);

  readonly relatorio = signal<RealizadoPrevisto | null>(null);
  readonly carregando = signal(false);
  readonly erro = signal('');

  /** O período todo primeiro; os meses só quando há mais de um (com um, seria a mesma tabela). */
  readonly blocos = computed<MesRealizadoPrevisto[]>(() => {
    const relatorio = this.relatorio();
    if (relatorio === null) {
      return [];
    }
    if (relatorio.meses.length > 1) {
      return [relatorio.periodo, ...relatorio.meses];
    }
    return [relatorio.periodo];
  });

  readonly exportar = () => this.api.exportarRealizadoPrevisto(this.de(), this.ate(), this.empresaId(), this.bpo.escolhido());

  constructor() {
    this.api.listarEmpresas().subscribe({
      next: empresas => this.empresas.set(empresas.filter(e => e.ativo)),
      error: () => this.empresas.set([])
    });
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
    this.api.obterRealizadoPrevisto(this.de(), this.ate(), this.empresaId(), this.bpo.escolhido()).subscribe({
      next: relatorio => {
        this.relatorio.set(relatorio);
        this.carregando.set(false);
      },
      error: erro => {
        this.erro.set(mensagemDaApi(erro, 'Não consegui montar o realizado × previsto.'));
        this.carregando.set(false);
      }
    });
  }
}
