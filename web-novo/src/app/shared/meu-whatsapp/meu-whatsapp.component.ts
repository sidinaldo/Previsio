import { Component, inject, input, signal } from '@angular/core';

import { mensagemDaApi } from '../../core/mensagem-erro';
import { MeuWhatsApp } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../carregando.directive';

/**
 * "Meu WhatsApp": o número de quem está logado e a autorização para receber os alertas por lá.
 * O consentimento é sempre da própria pessoa; quem não autorizar continua só com o e-mail.
 */
@Component({
  selector: 'app-meu-whatsapp',
  imports: [CarregandoDirective],
  template: `
    <section class="pv-secao">
      <div class="pv-secao__cabecalho">
        <h2 class="pv-card__titulo">Meu WhatsApp</h2>
        <p class="pv-card__descricao">Para receber os avisos de vencimento e o resumo também pelo WhatsApp, quando {{ doClienteFinal() ? 'o seu BPO' : 'a rede' }} ligar.</p>
      </div>
      <div class="card pv-secao__card">
        @if (carregado()) {
          <div class="card-body pv-resumo">
            @if (mensagem()) {
              <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
            }
            @if (erro()) {
              <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
            }
            <div class="pv-resumo__linha">
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="meu-whatsapp-telefone">Celular com DDD</label>
                <input id="meu-whatsapp-telefone" type="tel" class="pv-campo pv-campo--texto" placeholder="(84) 99999-0000"
                       [value]="telefone()" (input)="telefone.set(texto($event))">
              </div>
            </div>
            <div class="form-check">
              <label class="form-check-label">
                <input id="meu-whatsapp-optin" class="form-check-input" type="checkbox" [checked]="optIn()" (change)="optIn.set(marcado($event))">
                Autorizo o Previsio a me mandar os avisos da {{ doClienteFinal() ? 'minha empresa' : 'rede' }} por WhatsApp
                <span class="form-check-sign"><span class="check"></span></span>
              </label>
            </div>
            <p class="pv-formulario__ajuda">
              @if (!recebeAlertasDaRede()) {
                Administradores não recebem os avisos diários das redes; o número serve para o "Enviar para o meu WhatsApp".
              } @else {
                No máximo uma mensagem de cada tipo por dia, na hora escolhida {{ doClienteFinal() ? 'pelo seu BPO' : 'pela rede' }}. Desmarque quando quiser parar.
              }
            </p>
          </div>
          <div class="pv-formulario__acoes">
            <button type="button" class="btn btn-info" [pvCarregando]="salvando()" [disabled]="salvando()" (click)="salvar()">Salvar</button>
          </div>
        } @else if (erro()) {
          <div class="card-body"><div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div></div>
        } @else {
          <div class="card-body"><p class="pv-formulario__ajuda">Carregando...</p></div>
        }
      </div>
    </section>
  `
})
export class MeuWhatsAppComponent {
  private readonly api = inject(PrevisioService);

  /** Usuário de cliente final de BPO: o texto fala da empresa dele e do BPO, não da rede. */
  readonly doClienteFinal = input(false);

  readonly carregado = signal(false);
  readonly telefone = signal('');
  readonly optIn = signal(false);
  readonly recebeAlertasDaRede = signal(true);
  readonly salvando = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');

  constructor() {
    this.api.obterMeuWhatsApp().subscribe({
      next: dados => {
        this.preencher(dados);
        this.carregado.set(true);
      },
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar o seu WhatsApp.'))
    });
  }

  salvar(): void {
    this.mensagem.set('');
    this.erro.set('');
    this.salvando.set(true);
    const telefone = this.telefone().trim();
    this.api.alterarMeuWhatsApp({ telefone: telefone === '' ? null : telefone, optIn: this.optIn() }).subscribe({
      next: dados => {
        this.preencher(dados);
        this.salvando.set(false);
        this.mensagem.set(dados.optIn ? 'WhatsApp salvo: você vai receber os avisos por lá.' : 'WhatsApp salvo, sem autorização para os avisos.');
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar o seu WhatsApp.'));
      }
    });
  }

  texto(evento: Event): string {
    return (evento.target as HTMLInputElement).value;
  }

  marcado(evento: Event): boolean {
    return (evento.target as HTMLInputElement).checked;
  }

  private preencher(dados: MeuWhatsApp): void {
    this.telefone.set(dados.telefone ?? '');
    this.optIn.set(dados.optIn);
    this.recebeAlertasDaRede.set(dados.recebeAlertasDaRede !== false);
  }
}
