import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink, UrlTree } from '@angular/router';
import { Subscription } from 'rxjs';

import { BpoService } from '../../core/bpo.service';
import { TIPOS_FILA } from '../../core/fila';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { Fila, ItemFila } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../../shared/carregando.directive';
import { SeletorClienteFinalComponent } from '../../shared/seletor-cliente-final/seletor-cliente-final.component';

/** Itens de cada bloco antes do "Mostrar todos". */
export const ITENS_POR_BLOCO = 10;

/**
 * Fila do dia da equipe do BPO: o que precisa de alguém, em ordem, com o link para resolver. A API monta
 * a fila; o item sai sozinho quando é resolvido. Dá para adiar até uma data, com o motivo.
 */
@Component({
  selector: 'app-fila',
  imports: [FormsModule, RouterLink, CurrencyPipe, DatePipe, CarregandoDirective, SeletorClienteFinalComponent],
  templateUrl: './fila.component.html'
})
export class FilaComponent {
  private readonly api = inject(PrevisioService);
  private readonly router = inject(Router);
  protected readonly bpo = inject(BpoService);

  readonly fila = signal<Fila | null>(null);
  readonly carregando = signal(false);
  readonly erro = signal('');
  readonly mensagem = signal('');
  readonly abertos = signal<string[]>([]);
  readonly verAdiados = signal(false);

  // Formulário de adiar, aberto embaixo de um item por vez
  readonly adiando = signal<ItemFila | null>(null);
  readonly ate = signal('');
  readonly motivo = signal('');
  readonly enviando = signal(false);
  readonly erroAdiar = signal('');
  readonly primeiraData = dataIso(1);
  readonly ultimaData = dataIso(90);

  readonly blocos = computed(() => {
    const itens = this.fila()?.itens ?? [];
    const abertos = this.abertos();
    return TIPOS_FILA
      .map(tipo => {
        const doTipo = itens.filter(item => item.tipo === tipo.tipo);
        const todos = abertos.includes(tipo.tipo);
        return { ...tipo, total: doTipo.length, itens: todos ? doTipo : doTipo.slice(0, ITENS_POR_BLOCO) };
      })
      .filter(bloco => bloco.total > 0);
  });
  readonly adiados = computed(() => this.fila()?.adiados ?? []);

  private consulta: Subscription | null = null;

  constructor() {
    effect(aoLimpar => {
      const ativo = this.bpo.ativo();
      this.bpo.escolhido();
      untracked(() => {
        this.fila.set(null);
        this.adiando.set(null);
        this.mensagem.set('');
        if (ativo) {
          this.carregar();
        }
      });
      aoLimpar(() => this.consulta?.unsubscribe());
    });
  }

  carregar(): void {
    this.consulta?.unsubscribe();
    this.carregando.set(true);
    this.erro.set('');
    this.consulta = this.api.obterFila(this.bpo.escolhido()).subscribe({
      next: fila => {
        this.fila.set(fila);
        this.carregando.set(false);
      },
      error: erro => {
        this.erro.set(mensagemDaApi(erro, 'Não consegui carregar a fila do dia.'));
        this.carregando.set(false);
      }
    });
  }

  /** O link da API já vem com os filtros da tela que resolve. */
  link(item: ItemFila): UrlTree {
    return this.router.parseUrl(item.link);
  }

  mostrarTodos(tipo: string): void {
    this.abertos.update(lista => [...lista, tipo]);
  }

  abrirAdiar(item: ItemFila): void {
    this.mensagem.set('');
    this.erroAdiar.set('');
    this.ate.set(this.primeiraData);
    this.motivo.set('');
    this.adiando.set(item);
  }

  adiar(): void {
    const item = this.adiando();
    if (item === null || this.enviando()) {
      return;
    }
    this.erroAdiar.set('');
    this.enviando.set(true);
    this.api.adiarFila(item.chaves, this.ate(), this.motivo().trim()).subscribe({
      next: () => {
        this.enviando.set(false);
        this.adiando.set(null);
        this.mensagem.set('Adiado: ' + item.titulo + '.');
        this.carregar();
      },
      error: erro => {
        this.enviando.set(false);
        this.erroAdiar.set(mensagemDaApi(erro, 'Não consegui adiar. Tente de novo.'));
      }
    });
  }

  retomar(item: ItemFila): void {
    this.mensagem.set('');
    this.api.retomarFila(item.chaves).subscribe({
      next: () => {
        this.mensagem.set('De volta para a fila: ' + item.titulo + '.');
        this.carregar();
      },
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui devolver para a fila.'))
    });
  }
}

// Hoje + N dias, no fuso do navegador, para o campo de data
function dataIso(dias: number): string {
  const data = new Date();
  data.setDate(data.getDate() + dias);
  const mes = String(data.getMonth() + 1).padStart(2, '0');
  const dia = String(data.getDate()).padStart(2, '0');
  return data.getFullYear() + '-' + mes + '-' + dia;
}
