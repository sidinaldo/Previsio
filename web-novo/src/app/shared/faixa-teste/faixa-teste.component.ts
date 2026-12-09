import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';

import { ClientesService } from '../../core/clientes.service';
import { Cliente } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { ErpService } from '../../core/erp.service';

/**
 * Faixa no topo durante o teste grátis: quantos dias faltam e, quando acaba, que o Previsio parou.
 * Também a parada por cobrança (inadimplência, cancelamento) com o prazo de leitura, e o aviso de uso
 * acima do limite do plano. Tudo decidido pela API (bloqueio, somenteLeituraAte, avisoLimite).
 * O admin vê a do cliente escolhido (com link para contratar); o usuário do cliente, a da própria rede.
 */
@Component({
  selector: 'app-faixa-teste',
  imports: [DatePipe, RouterLink],
  template: `
    @if (cliente(); as c) {
      @if (c.bloqueio === 'Inadimplente' || c.bloqueio === 'Cancelada') {
        <div class="pv-faixa-teste pv-faixa-teste--encerrado" role="alert">
          <i class="material-icons" aria-hidden="true">pause_circle</i>
          <span>
            @if (c.bloqueio === 'Inadimplente') {
              <strong>Pagamento em atraso.</strong>
            } @else {
              <strong>Assinatura cancelada e período pago encerrado.</strong>
            }
            O Previsio parou de ler as notas do e-mail e de lançar no {{ erp() }}.
            Os dados continuam disponíveis para consulta até {{ c.somenteLeituraAte | date:'dd/MM/yyyy' }}.
            @if (ehAdmin() && c.exclusaoLiberada) {
              O prazo de leitura passou: a exclusão manual está liberada (nada é apagado sozinho).
            }
            @if (!ehAdmin()) {
              @if (c.bloqueio === 'Inadimplente') {
                A fatura em aberto está em Meu plano. Depois do pagamento, o processamento volta sozinho.
              } @else {
                Para continuar, fale com a Soft.IO.
              }
            }
          </span>
          @if (ehAdmin()) {
            <a class="pv-faixa-teste__link" [routerLink]="['/pages/clientes', c.id]">Ver cobrança</a>
          } @else if (c.bloqueio === 'Inadimplente' && gestao()) {
            <a class="pv-faixa-teste__link" routerLink="/pages/meu-plano">Ver faturas</a>
          }
        </div>
      } @else if (c.contrato === 'EmTeste') {
        <div class="pv-faixa-teste" [class.pv-faixa-teste--fim]="(c.diasRestantesTeste ?? 0) <= 3" role="status">
          <i class="material-icons" aria-hidden="true">hourglass_top</i>
          <span>
            @if (c.diasRestantesTeste === 1) {
              <strong>Último dia do teste grátis</strong>
            } @else {
              <strong>Teste grátis: faltam {{ c.diasRestantesTeste }} dias</strong>
            }
            (até {{ c.testeUltimoDia | date:'dd/MM/yyyy' }}).
            @if (ehAdmin()) {
              {{ c.nome }} ainda não contratou.
            } @else {
              Depois disso o Previsio para de ler as notas e lançar no {{ erp() }}. Para continuar, fale com a Soft.IO.
            }
          </span>
          @if (ehAdmin()) {
            <a class="pv-faixa-teste__link" [routerLink]="['/pages/clientes', c.id]">Contratar ou prorrogar</a>
          }
        </div>
      } @else if (c.contrato === 'TesteEncerrado') {
        <div class="pv-faixa-teste pv-faixa-teste--encerrado" role="alert">
          <i class="material-icons" aria-hidden="true">pause_circle</i>
          <span>
            <strong>O teste grátis acabou em {{ c.testeUltimoDia | date:'dd/MM/yyyy' }}.</strong>
            O Previsio parou de ler as notas do e-mail e de lançar no {{ erp() }}.
            @if (c.somenteLeituraAte) {
              Os dados continuam disponíveis para consulta até {{ c.somenteLeituraAte | date:'dd/MM/yyyy' }}.
            } @else {
              Os dados continuam aqui.
            }
            @if (ehAdmin() && c.exclusaoLiberada) {
              O prazo de leitura passou: a exclusão manual está liberada (nada é apagado sozinho).
            }
            @if (!ehAdmin()) {
              Para continuar, fale com a Soft.IO.
            }
          </span>
          @if (ehAdmin()) {
            <a class="pv-faixa-teste__link" [routerLink]="['/pages/clientes', c.id]">Contratar ou prorrogar</a>
          }
        </div>
      }
      @if (c.avisoLimite) {
        <div class="pv-faixa-teste pv-faixa-teste--limite" role="status">
          <i class="material-icons" aria-hidden="true">info</i>
          <span>{{ c.avisoLimite }}</span>
          @if (ehAdmin()) {
            <a class="pv-faixa-teste__link" [routerLink]="['/pages/clientes', c.id]">Mudar o plano</a>
          }
        </div>
      }
    }
  `
})
export class FaixaTesteComponent {
  /** Nome do ERP da rede nos textos (vem da API). */
  protected readonly erp = inject(ErpService).nome;

  private readonly api = inject(PrevisioService);
  private readonly sessao = inject(SessaoService);
  private readonly clientes = inject(ClientesService);

  readonly ehAdmin = this.sessao.ehAdmin;
  readonly gestao = this.sessao.gereUsuarios;
  private readonly daRede = signal<Cliente | null>(null);

  // Admin: o cliente escolhido na lista que o layout já carregou. Usuário do cliente: busca a própria rede.
  readonly cliente = computed(() => {
    if (this.ehAdmin()) {
      const id = this.sessao.clienteId();
      return this.clientes.lista().find(cliente => cliente.id === id) ?? null;
    }
    return this.daRede();
  });

  constructor() {
    effect(() => {
      const id = this.sessao.clienteId();
      const admin = this.ehAdmin();
      untracked(() => {
        if (admin || id === null) {
          return;
        }
        this.api.obterCliente(id).subscribe({
          next: cliente => this.daRede.set(cliente),
          error: () => this.daRede.set(null)
        });
      });
    });
  }
}
