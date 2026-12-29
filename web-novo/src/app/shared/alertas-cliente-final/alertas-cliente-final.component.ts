import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { mensagemDaApi } from '../../core/mensagem-erro';
import { AlertasClienteFinal, ClienteFinal } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../carregando.directive';
import { DIAS_DA_SEMANA, TODO_DIA_UTIL } from '../resumo-semanal/resumo-semanal.component';

/**
 * Modo BPO: WhatsApp, horários, antecedência e fluxo de caixa de um cliente final. "O do BPO" (nulo)
 * acompanha a configuração geral; a equipe do BPO segue sempre o horário do BPO.
 */
@Component({
  selector: 'app-alertas-cliente-final',
  imports: [FormsModule, CarregandoDirective],
  template: `
    <div class="pv-alertas-final" role="group" [attr.aria-label]="'Configurar ' + clienteFinal().nome">
      <h3 class="pv-alertas-final__titulo">Configurar {{ clienteFinal().nome }}</h3>
      @if (erro()) {
        <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
      }
      @if (dados(); as d) {
        @if (clienteFinal().destinoAlertas === 'Bpo') {
          <div class="alert alert-warning" role="status">
            <span>Os alertas deste cliente final vão só para o BPO. Para ele receber, mude "Alertas e resumo" para
              "Só para o cliente final" ou "Para os dois".</span>
          </div>
        }
        <form (ngSubmit)="salvar()">
          <div class="form-check">
            <label class="form-check-label">
              <input id="final-whatsapp-alerta" class="form-check-input" type="checkbox" name="alerta" [(ngModel)]="d.whatsAppAlertaAtivo">
              Vencimentos pelo WhatsApp do cliente
              <span class="form-check-sign"><span class="check"></span></span>
            </label>
          </div>
          <div class="form-check">
            <label class="form-check-label">
              <input id="final-whatsapp-resumo" class="form-check-input" type="checkbox" name="resumo" [(ngModel)]="d.whatsAppResumoAtivo">
              Resumo pelo WhatsApp do cliente
              <span class="form-check-sign"><span class="check"></span></span>
            </label>
          </div>
          <p class="pv-formulario__ajuda">
            @if (!d.whatsAppDisponivel) {
              O envio por WhatsApp ainda não está ligado no servidor.
            }
            Só recebe quem é usuário deste cliente final e autorizou o próprio número na tela "Avisos no WhatsApp"
            ({{ d.whatsAppDestinatarios }} {{ d.whatsAppDestinatarios === 1 ? 'pessoa' : 'pessoas' }} agora).
          </p>
          <div class="pv-alertas-final__campos">
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="final-alerta-hora">Hora dos vencimentos</label>
              <select id="final-alerta-hora" class="pv-campo" name="alertaHora" [(ngModel)]="d.alertaHora">
                <option [ngValue]="null">A do BPO ({{ hora(d.bpoAlertaHora) }})</option>
                @for (h of horas; track h) { <option [ngValue]="h">{{ hora(h) }}</option> }
              </select>
            </div>
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="final-antecedencia">Antecedência no WhatsApp</label>
              <select id="final-antecedencia" class="pv-campo" name="antecedencia" [(ngModel)]="d.whatsAppAntecedenciaDias">
                <option [ngValue]="null">A do BPO ({{ antecedencia(d.bpoWhatsAppAntecedenciaDias) }})</option>
                @for (dias of [1, 3, 7]; track dias) { <option [ngValue]="dias">{{ antecedencia(dias) }}</option> }
              </select>
            </div>
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="final-resumo-dia">Dia do resumo</label>
              <select id="final-resumo-dia" class="pv-campo" name="resumoDia" [(ngModel)]="d.resumoDia">
                <option [ngValue]="null">O do BPO ({{ dia(d.bpoResumoDia) }})</option>
                <option [ngValue]="todoDiaUtil">{{ dia(todoDiaUtil) }}</option>
                @for (nome of dias; track $index) { <option [ngValue]="$index">{{ nome }}</option> }
              </select>
            </div>
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="final-resumo-hora">Hora do resumo</label>
              <select id="final-resumo-hora" class="pv-campo" name="resumoHora" [(ngModel)]="d.resumoHora">
                <option [ngValue]="null">A do BPO ({{ hora(d.bpoResumoHora) }})</option>
                @for (h of horas; track h) { <option [ngValue]="h">{{ hora(h) }}</option> }
              </select>
            </div>
            <div class="pv-resumo__campo">
              <label class="pv-rotulo" for="final-fluxo">Fluxo de caixa</label>
              <select id="final-fluxo" class="pv-campo" name="fluxo" [(ngModel)]="d.mostrarFluxoCaixa">
                <option [ngValue]="null">O do BPO ({{ d.bpoMostrarFluxoCaixa ? 'mostrar' : 'esconder' }})</option>
                <option [ngValue]="true">Mostrar</option>
                <option [ngValue]="false">Esconder</option>
              </select>
            </div>
          </div>
          <p class="pv-formulario__ajuda">
            Os horários valem para o e-mail e o WhatsApp que vão ao cliente; a equipe do BPO continua no horário do BPO.
            @if (semEmail(); as aviso) { {{ aviso }} }
          </p>
          <div class="pv-alertas-final__acoes">
            <button type="submit" class="btn btn-info btn-sm" [pvCarregando]="salvando()" [disabled]="salvando()">Salvar</button>
            <button type="button" class="btn btn-secundario btn-sm" (click)="fechar.emit()">Cancelar</button>
          </div>
        </form>
      } @else if (!erro()) {
        <p class="pv-formulario__ajuda">Carregando...</p>
      }
    </div>
  `
})
export class AlertasClienteFinalComponent {
  private readonly api = inject(PrevisioService);

  readonly clienteFinal = input.required<ClienteFinal>();
  readonly fechar = output<void>();
  readonly salvo = output<void>();

  protected readonly horas = Array.from({ length: 24 }, (_, i) => i);
  protected readonly dias = DIAS_DA_SEMANA;
  protected readonly todoDiaUtil = TODO_DIA_UTIL;
  protected readonly dados = signal<AlertasClienteFinal | null>(null);
  protected readonly erro = signal('');
  protected readonly salvando = signal(false);

  // O e-mail ao cliente depende de o BPO ter o envio ligado
  protected readonly semEmail = computed(() => {
    const d = this.dados();
    if (d === null || (d.bpoEmailAlertaAtivo && d.bpoEmailResumoAtivo)) {
      return '';
    }
    if (!d.bpoEmailAlertaAtivo && !d.bpoEmailResumoAtivo) {
      return 'Os e-mails de vencimentos e de resumo estão desligados no BPO: por e-mail, o cliente não recebe nada.';
    }
    if (!d.bpoEmailAlertaAtivo) {
      return 'O e-mail de vencimentos está desligado no BPO e não vai ao cliente.';
    }
    return 'O e-mail de resumo está desligado no BPO e não vai ao cliente.';
  });

  constructor() {
    effect(aoLimpar => {
      const id = this.clienteFinal().id;
      const busca = untracked(() => {
        this.dados.set(null);
        this.erro.set('');
        return this.api.obterAlertasClienteFinal(id).subscribe({
          next: dados => this.dados.set(dados),
          error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar a configuração do cliente final.'))
        });
      });
      aoLimpar(() => busca.unsubscribe());
    });
  }

  protected hora(h: number): string {
    return String(h).padStart(2, '0') + ':00';
  }

  protected dia(valor: number): string {
    if (valor === TODO_DIA_UTIL) {
      return 'Todo dia útil';
    }
    return DIAS_DA_SEMANA[valor];
  }

  protected antecedencia(dias: number): string {
    if (dias === 1) {
      return 'só hoje e amanhã';
    }
    return dias + ' dias antes';
  }

  protected salvar(): void {
    const d = this.dados();
    if (d === null) {
      return;
    }
    this.erro.set('');
    this.salvando.set(true);
    this.api.alterarAlertasClienteFinal(this.clienteFinal().id, {
      whatsAppAlertaAtivo: d.whatsAppAlertaAtivo,
      whatsAppResumoAtivo: d.whatsAppResumoAtivo,
      alertaHora: d.alertaHora,
      whatsAppAntecedenciaDias: d.whatsAppAntecedenciaDias,
      resumoDia: d.resumoDia,
      resumoHora: d.resumoHora,
      mostrarFluxoCaixa: d.mostrarFluxoCaixa
    }).subscribe({
      next: () => {
        this.salvando.set(false);
        this.salvo.emit();
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar a configuração do cliente final.'));
      }
    });
  }
}
