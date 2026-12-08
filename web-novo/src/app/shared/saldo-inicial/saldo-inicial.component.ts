import { Component, computed, inject, input, output, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';

import { dataIso } from '../../core/filtro-contas';
import { mensagemDaApi } from '../../core/mensagem-erro';
import { TotalEmpresa } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { CarregandoDirective } from '../carregando.directive';

/**
 * Card "Saldo inicial" da empresa: o saldo bancário numa data, ponto de partida do saldo projetado.
 * Quem pode alterar (Admin e Gestor) vem da API no usuário; o Cliente só vê.
 */
@Component({
  selector: 'app-saldo-inicial',
  imports: [CurrencyPipe, DatePipe, CarregandoDirective],
  template: `
    <div class="card">
      <div class="pv-card__cabecalho">
        <div>
          <h2 class="pv-card__titulo">Saldo inicial</h2>
          <p class="pv-card__descricao">Saldo da conta bancária da empresa numa data: é o ponto de partida do saldo projetado.</p>
        </div>
      </div>
      <div class="card-body pv-resumo">
        @if (mensagem()) {
          <div class="alert alert-success" role="status"><span>{{ mensagem() }}</span></div>
        }
        @if (erro()) {
          <div class="alert alert-danger" role="alert"><span>{{ erro() }}</span></div>
        }

        @if (empresa().saldoInicialInformado) {
          <p class="pv-saldo-inicial__valor" [class.pv-valor--negativo]="(empresa().saldoInicial ?? 0) < 0">
            {{ empresa().saldoInicial | currency:'BRL' }}
          </p>
          <p class="pv-formulario__ajuda">Saldo inicial em {{ empresa().saldoInicialData | date:'dd/MM/yyyy' }}</p>
        } @else {
          <p class="pv-formulario__ajuda text-warning" role="note">{{ empresa().avisoSaldoInicial }}</p>
        }
        <p class="pv-formulario__ajuda">
          Saldo projetado em {{ dias() }} dias:
          <strong [class.pv-valor--negativo]="(empresa().saldoAcumulado ?? 0) < 0">{{ (empresa().saldoAcumulado ?? 0) | currency:'BRL' }}</strong>
        </p>

        @if (podeAlterar()) {
          @if (editando()) {
            <div class="pv-resumo__linha">
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="saldo-inicial-valor">Saldo (R$, pode ser negativo)</label>
                <input id="saldo-inicial-valor" type="number" step="0.01" class="pv-campo pv-campo--texto"
                       [value]="valor()" (input)="valor.set(texto($event))">
              </div>
              <div class="pv-resumo__campo">
                <label class="pv-rotulo" for="saldo-inicial-data">Data do saldo</label>
                <input id="saldo-inicial-data" type="date" class="pv-campo pv-campo--texto" [max]="hoje"
                       [value]="data()" (input)="data.set(texto($event))">
              </div>
            </div>
            <div class="pv-formulario__acoes">
              <button type="button" class="btn btn-info" [pvCarregando]="salvando()" [disabled]="salvando()" (click)="salvar()">Salvar</button>
              <button type="button" class="btn btn-secundario" [disabled]="salvando()" (click)="editando.set(false)">Cancelar</button>
            </div>
          } @else {
            <div class="pv-formulario__acoes">
              <button type="button" class="btn btn-secundario" (click)="editar()">
                {{ empresa().saldoInicialInformado ? 'Alterar saldo' : 'Informar saldo' }}
              </button>
              @if (empresa().saldoInicialInformado) {
                <button type="button" class="btn btn-link" [disabled]="salvando()" (click)="remover()">Apagar saldo</button>
              }
            </div>
          }
        }
      </div>
    </div>
  `
})
export class SaldoInicialComponent {
  private readonly previsio = inject(PrevisioService);
  private readonly sessao = inject(SessaoService);

  readonly empresa = input.required<TotalEmpresa>();
  readonly dias = input(30);
  /** Avisa a tela para buscar o painel de novo (o saldo projetado muda). */
  readonly alterado = output<void>();

  readonly podeAlterar = computed(() => this.sessao.usuario()?.podeAlterarSaldoInicial === true);
  readonly hoje = dataIso(new Date());

  readonly editando = signal(false);
  readonly valor = signal('');
  readonly data = signal('');
  readonly salvando = signal(false);
  readonly mensagem = signal('');
  readonly erro = signal('');

  editar(): void {
    const e = this.empresa();
    this.valor.set(e.saldoInicial === null || e.saldoInicial === undefined ? '' : e.saldoInicial.toFixed(2));
    this.data.set(e.saldoInicialData ? e.saldoInicialData.slice(0, 10) : this.hoje);
    this.mensagem.set('');
    this.erro.set('');
    this.editando.set(true);
  }

  salvar(): void {
    // Só conveniência de digitação: quem valida de verdade é a API
    const texto = this.valor().trim();
    if (texto === '' || Number.isNaN(Number(texto))) {
      this.erro.set('Informe o saldo inicial.');
      return;
    }
    this.salvando.set(true);
    this.erro.set('');
    this.previsio.alterarSaldoInicial(this.empresa().empresaId, { valor: Number(texto), data: this.data() || null }).subscribe({
      next: () => {
        this.salvando.set(false);
        this.editando.set(false);
        this.mensagem.set('Saldo inicial salvo.');
        this.alterado.emit();
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui salvar o saldo inicial.'));
      }
    });
  }

  remover(): void {
    this.salvando.set(true);
    this.erro.set('');
    this.previsio.removerSaldoInicial(this.empresa().empresaId).subscribe({
      next: () => {
        this.salvando.set(false);
        this.mensagem.set('Saldo inicial apagado: a projeção volta a partir de zero.');
        this.alterado.emit();
      },
      error: erro => {
        this.salvando.set(false);
        this.erro.set(mensagemDaApi(erro, 'Não consegui apagar o saldo inicial.'));
      }
    });
  }

  texto(evento: Event): string {
    return (evento.target as HTMLInputElement).value;
  }
}
