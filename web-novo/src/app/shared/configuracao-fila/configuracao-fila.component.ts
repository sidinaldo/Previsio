import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { TIPOS_FILA } from '../../core/fila';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { ConfiguracaoFila, TipoItemFila } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../carregando.directive';

/** Fila do dia do BPO: o que entra, com que antecedência e se é a tela inicial da equipe. */
@Component({
  selector: 'app-configuracao-fila',
  imports: [FormsModule, CarregandoDirective],
  template: `
    <section class="pv-secao">
      <div class="pv-secao__cabecalho">
        <h2 class="pv-card__titulo">Fila do dia</h2>
        <p class="pv-card__descricao">O que aparece na fila da equipe. A ordem é sempre a mesma: do que trava o resto ao que vem depois.</p>
      </div>
      <div class="card pv-secao__card">
        <form class="card-body" (ngSubmit)="salvar()">
          @if (mensagem()) {
            <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
          }
          @if (erro()) {
            <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
          }
          @if (dados(); as d) {
            @for (opcao of tipos; track opcao.tipo) {
              <div class="form-check">
                <label class="form-check-label" [title]="opcao.ajuda">
                  <input class="form-check-input" type="checkbox" [id]="'fila-' + opcao.tipo" [name]="opcao.tipo"
                         [checked]="d.tipos.includes(opcao.tipo)" (change)="alternar(opcao.tipo)">
                  {{ opcao.titulo }}
                  <span class="form-check-sign"><span class="check"></span></span>
                </label>
              </div>
            }
            <div class="pv-alertas-final__campos">
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="fila-dias-contas">Próximos vencimentos (dias)</label>
                <input id="fila-dias-contas" class="pv-campo pv-campo--texto" type="number" min="1" max="15" name="diasContas" [(ngModel)]="d.diasContas">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="fila-dias-certificado">Avisar do certificado (dias antes)</label>
                <input id="fila-dias-certificado" class="pv-campo pv-campo--texto" type="number" min="1" max="90" name="diasCertificado" [(ngModel)]="d.diasCertificado">
              </div>
            </div>
            <div class="form-check">
              <label class="form-check-label">
                <input id="fila-tela-inicial" class="form-check-input" type="checkbox" name="telaInicial" [(ngModel)]="d.telaInicial">
                Abrir o Previsio direto na fila, para toda a equipe
                <span class="form-check-sign"><span class="check"></span></span>
              </label>
            </div>
            <p class="pv-formulario__ajuda">A tela inicial muda no próximo login de cada pessoa.</p>
            <div class="pv-formulario__acoes">
              <button type="submit" class="btn btn-info" [pvCarregando]="salvando()" [disabled]="salvando()">Salvar</button>
            </div>
          } @else if (!erro()) {
            <p class="pv-formulario__ajuda">Carregando...</p>
          }
        </form>
      </div>
    </section>
  `
})
export class ConfiguracaoFilaComponent {
  private readonly api = inject(PrevisioService);

  protected readonly tipos = TIPOS_FILA;
  readonly dados = signal<ConfiguracaoFila | null>(null);
  readonly salvando = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');

  constructor() {
    this.api.obterConfiguracaoFila().subscribe({
      next: dados => this.dados.set(dados),
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar a configuração da fila.'))
    });
  }

  alternar(tipo: TipoItemFila): void {
    this.dados.update(d => {
      if (d === null) {
        return null;
      }
      if (d.tipos.includes(tipo)) {
        return { ...d, tipos: d.tipos.filter(item => item !== tipo) };
      }
      return { ...d, tipos: [...d.tipos, tipo] };
    });
  }

  salvar(): void {
    const dados = this.dados();
    if (dados === null) {
      return;
    }
    this.mensagem.set('');
    this.erro.set('');
    this.salvando.set(true);
    // Campo vazio vira 0 e a API explica o limite
    this.api.alterarConfiguracaoFila({ ...dados, diasContas: dados.diasContas ?? 0, diasCertificado: dados.diasCertificado ?? 0 }).subscribe({
      next: salvos => {
        this.salvando.set(false);
        this.dados.set(salvos);
        this.mensagem.set('Fila do dia salva.');
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar a configuração da fila.'));
      }
    });
  }
}
