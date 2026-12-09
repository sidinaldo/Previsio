import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { mensagemDaApi } from '../../core/mensagem-erro';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../carregando.directive';

/**
 * Limite de desvio do realizado × previsto da rede (1% a 100%, padrão 10%): a categoria com
 * diferença acima dele fica em destaque na aba e na planilha. A API valida e guarda.
 */
@Component({
  selector: 'app-limite-desvio',
  imports: [FormsModule, CarregandoDirective],
  template: `
    <section class="pv-secao">
      <div class="pv-secao__cabecalho">
        <h2 class="pv-card__titulo">Realizado × previsto</h2>
        <p class="pv-card__descricao">A partir de quanto de diferença uma categoria fica em destaque no relatório.</p>
      </div>
      <div class="card pv-secao__card">
        <form class="card-body" (ngSubmit)="salvar()">
          @if (mensagem()) {
            <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
          }
          @if (erro()) {
            <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
          }
          <div class="pv-resumo__campo">
            <label class="pv-rotulo" for="limite-desvio">Destacar desvio acima de (%)</label>
            <input id="limite-desvio" class="pv-campo pv-campo--texto" type="number" min="1" max="100" step="1" name="percentual"
                   [(ngModel)]="percentual">
          </div>
          <p class="pv-formulario__ajuda">Vale para mais ou para menos: com 10%, R$ 10.000 previstos e R$ 12.000 realizados (+20%) ficam em destaque.</p>
          <div class="pv-formulario__acoes">
            <button type="submit" class="btn btn-info" [pvCarregando]="salvando()" [disabled]="salvando()">Salvar</button>
          </div>
        </form>
      </div>
    </section>
  `
})
export class LimiteDesvioComponent {
  private readonly api = inject(PrevisioService);

  readonly percentual = signal<number | null>(null);
  readonly salvando = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');

  constructor() {
    this.api.obterLimiteDesvio().subscribe({
      next: limite => this.percentual.set(limite.percentual),
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar o limite de desvio.'))
    });
  }

  salvar(): void {
    this.mensagem.set('');
    this.erro.set('');
    this.salvando.set(true);
    this.api.alterarLimiteDesvio(Number(this.percentual())).subscribe({
      next: limite => {
        this.salvando.set(false);
        this.percentual.set(limite.percentual);
        this.mensagem.set('Limite salvo: ' + limite.percentual + '%.');
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar o limite de desvio.'));
      }
    });
  }
}
