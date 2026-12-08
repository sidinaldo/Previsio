import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';

import { mensagemDaApi } from '../../core/mensagem-erro';
import { AlteracaoResumoSemanal, ResumoSemanal } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { CarregandoDirective } from '../carregando.directive';

export const DIAS_DA_SEMANA = ['Domingo', 'Segunda-feira', 'Terça-feira', 'Quarta-feira', 'Quinta-feira', 'Sexta-feira', 'Sábado'];

/** Valor do dia para mandar de segunda a sexta (0 a 6 são os dias da semana). */
export const TODO_DIA_UTIL = 7;

/**
 * Card do resumo por e-mail de uma rede: liga/desliga, dia (um dia da semana ou todo dia útil) e hora,
 * e "Enviar para mim agora".
 * Usado na tela Empresas (pelo financeiro da rede e pelo admin) e no detalhe do cliente (admin).
 */
@Component({
  selector: 'app-resumo-semanal',
  imports: [FormsModule, DatePipe, CarregandoDirective],
  template: `
    <section class="pv-secao">
      <div class="pv-secao__cabecalho">
        <h2 class="pv-card__titulo">Resumo por e-mail</h2>
        <p class="pv-card__descricao">
          O que vence nos próximos 7 dias, o total dos próximos 30, as notas recebidas desde o último resumo e o que está pendente.
        </p>
      </div>
      <div class="card pv-secao__card">
      @if (resumo(); as atual) {
        <form (ngSubmit)="salvar()">
          <div class="card-body pv-resumo">
            @if (mensagem()) {
              <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
            }
            @if (erro()) {
              <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
            }
            <div class="pv-resumo__linha">
              <div class="form-check">
                <label class="form-check-label">
                  <input class="form-check-input" type="checkbox" name="ativo" [(ngModel)]="ativo">
                  Enviar o resumo por e-mail
                  <span class="form-check-sign"><span class="check"></span></span>
                </label>
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="resumo-dia">Dia</label>
                <span class="pv-campo-grupo bmd-form-group">
                  <select id="resumo-dia" class="pv-campo" name="dia" [(ngModel)]="dia" [disabled]="!ativo() && !whatsAppAtivo()">
                    <option [ngValue]="todoDiaUtil">Todo dia útil (seg a sex)</option>
                    @for (nome of dias; track $index) {
                      <option [ngValue]="$index">{{ nome }}</option>
                    }
                  </select>
                </span>
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="resumo-hora">Hora</label>
                <span class="pv-campo-grupo bmd-form-group">
                  <select id="resumo-hora" class="pv-campo" name="hora" [(ngModel)]="hora" [disabled]="!ativo() && !whatsAppAtivo()">
                    @for (h of horas; track h) {
                      <option [ngValue]="h">{{ rotuloHora(h) }}</option>
                    }
                  </select>
                </span>
              </div>
            </div>
            <p class="pv-formulario__ajuda">
              @if (atual.destinatarios === 0) {
                Nenhum usuário ativo nesta rede ainda. Cadastre um em Usuários para o resumo ter quem receba.
              } @else if (atual.destinatarios === 1) {
                Vai para 1 usuário da rede, no horário de Brasília.
              } @else {
                Vai para os {{ atual.destinatarios }} usuários da rede, no horário de Brasília.
              }
              @if (atual.ultimoEnvioEm) {
                Último envio em {{ atual.ultimoEnvioEm | date:'dd/MM/yyyy HH:mm' }}.
              }
            </p>
            @if (atual.whatsAppDisponivel) {
              <div class="form-check">
                <label class="form-check-label">
                  <input id="resumo-whatsapp" class="form-check-input" type="checkbox" name="whatsAppAtivo" [(ngModel)]="whatsAppAtivo">
                  Enviar o mesmo resumo pelo WhatsApp
                  <span class="form-check-sign"><span class="check"></span></span>
                </label>
              </div>
              <p class="pv-formulario__ajuda">
                No mesmo dia e hora, só na hora marcada. Vai para quem cadastrou o próprio WhatsApp e autorizou em Configurações
                ({{ atual.whatsAppDestinatarios ?? 0 }} {{ atual.whatsAppDestinatarios === 1 ? 'pessoa' : 'pessoas' }} agora).
              </p>
            }
          </div>
          <div class="pv-formulario__acoes">
            <button type="button" class="btn btn-secundario" [pvCarregando]="acao() === 'teste'" [disabled]="acao() !== null"
                    (click)="enviarTeste()">
              <i class="material-icons" aria-hidden="true">send</i> Enviar para mim agora
            </button>
            <button type="submit" class="btn btn-info" [pvCarregando]="acao() === 'salvar'" [disabled]="acao() !== null">Salvar</button>
          </div>
        </form>
      } @else if (erro()) {
        <div class="card-body"><div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div></div>
      } @else {
        <div class="card-body"><p class="pv-formulario__ajuda">Carregando...</p></div>
      }
    </div>
    </section>
  `
})
export class ResumoSemanalComponent {
  private readonly api = inject(PrevisioService);

  readonly clienteId = input.required<number>();

  readonly dias = DIAS_DA_SEMANA;
  readonly todoDiaUtil = TODO_DIA_UTIL;
  readonly horas = Array.from({ length: 24 }, (_, i) => i);

  readonly resumo = signal<ResumoSemanal | null>(null);
  readonly ativo = signal(true);
  readonly dia = signal(1);
  readonly hora = signal(7);
  readonly whatsAppAtivo = signal(false);
  readonly acao = signal<'salvar' | 'teste' | null>(null);
  readonly mensagem = signal('');
  readonly erro = signal('');

  constructor() {
    // Recarrega quando o admin troca de cliente
    effect(() => {
      const clienteId = this.clienteId();
      untracked(() => this.carregar(clienteId));
    });
  }

  /** "todo dia útil" ou "segunda-feira" */
  quando(dia: number): string {
    if (dia === TODO_DIA_UTIL) {
      return 'todo dia útil';
    }
    return this.dias[dia].toLowerCase();
  }

  rotuloHora(hora: number): string {
    return String(hora).padStart(2, '0') + 'h';
  }

  salvar(): void {
    this.limparMensagens();
    this.acao.set('salvar');
    const dados: AlteracaoResumoSemanal = { ativo: this.ativo(), dia: this.dia(), hora: this.hora() };
    if (this.resumo()?.whatsAppDisponivel) {
      dados.whatsAppAtivo = this.whatsAppAtivo();
    }
    this.api.alterarResumoSemanal(this.clienteId(), dados).subscribe({
      next: resumo => {
        this.preencher(resumo);
        this.acao.set(null);
        if (resumo.ativo || resumo.whatsAppAtivo) {
          this.mensagem.set('Resumo salvo: ' + this.quando(resumo.dia) + ', às ' + this.rotuloHora(resumo.hora) + '.');
        } else {
          this.mensagem.set('Resumo por e-mail desligado.');
        }
      },
      error: erro => {
        this.acao.set(null);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar o resumo. Tente de novo.'));
      }
    });
  }

  enviarTeste(): void {
    this.limparMensagens();
    this.acao.set('teste');
    this.api.enviarResumoSemanalTeste(this.clienteId()).subscribe({
      next: () => {
        this.acao.set(null);
        this.mensagem.set('Resumo enviado para o seu e-mail. Confira a caixa de entrada.');
      },
      error: erro => {
        this.acao.set(null);
        this.erro.set(mensagemDaApi(erro, 'Não consegui enviar o resumo. Tente de novo.'));
      }
    });
  }

  private carregar(clienteId: number): void {
    this.limparMensagens();
    this.resumo.set(null);
    this.api.obterResumoSemanal(clienteId).subscribe({
      next: resumo => this.preencher(resumo),
      error: erro => this.erro.set(mensagemDaApi(erro, 'Não consegui carregar o resumo por e-mail.'))
    });
  }

  private preencher(resumo: ResumoSemanal): void {
    this.resumo.set(resumo);
    this.ativo.set(resumo.ativo);
    this.dia.set(resumo.dia);
    this.hora.set(resumo.hora);
    this.whatsAppAtivo.set(resumo.whatsAppAtivo === true);
  }

  private limparMensagens(): void {
    this.mensagem.set('');
    this.erro.set('');
  }
}
