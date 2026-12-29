import { Component, computed, effect, inject, input, model } from '@angular/core';

import { BpoService } from '../../core/bpo.service';
import { SessaoService } from '../../core/sessao.service';

/**
 * Para quem valem as regras e o padrão da seção: "Geral do BPO" (nulo) ou um cliente final.
 * Quem só vê a própria carteira escolhe apenas entre os clientes finais dela.
 * Só aparece no modo BPO e quando a seção é da rede aberta; na rede comum não muda nada.
 */
@Component({
  selector: 'app-escopo-regras',
  template: `
    @if (visivel()) {
      <div class="card-body pv-resumo">
        <div class="pv-resumo__campo">
          <label class="pv-rotulo" [for]="campoId()">Configurar para</label>
          <span class="pv-campo-grupo bmd-form-group">
            <select [id]="campoId()" class="pv-campo pv-categorias__select" [disabled]="desabilitado()" (change)="mudar($event)">
              @if (!sessao.soCarteira()) {
                <option value="" [selected]="clienteFinalId() === null">Geral do BPO</option>
              }
              @for (item of bpo.clientesFinais(); track item.id) {
                <option [value]="item.id" [selected]="item.id === clienteFinalId()">{{ item.nome }}@if (!item.ativo) { (desativado)}</option>
              }
            </select>
          </span>
        </div>
        @if (sessao.soCarteira() && bpo.clientesFinais().length === 0) {
          <p class="pv-formulario__ajuda">Nenhum cliente final na sua carteira. Fale com o gestor.</p>
        } @else if (clienteFinalId() === null) {
          <p class="pv-formulario__ajuda">Vale para todos os clientes finais que não têm regra ou padrão próprio.</p>
        } @else {
          <p class="pv-formulario__ajuda">Vale só para as empresas deste cliente final e vem antes do geral do BPO.</p>
        }
      </div>
    }
  `
})
export class EscopoRegrasComponent {
  protected readonly bpo = inject(BpoService);
  protected readonly sessao = inject(SessaoService);

  readonly clienteId = input.required<number>();
  readonly campoId = input.required<string>();
  readonly desabilitado = input(false);
  readonly clienteFinalId = model<number | null>(null);

  // A lista de clientes finais é da rede aberta: em outra rede (detalhe do cliente, no admin) fica só o geral
  protected readonly visivel = computed(() => this.bpo.ativo() && this.sessao.clienteId() === this.clienteId());

  constructor() {
    // Quem só vê a carteira não mexe no geral do BPO: começa no primeiro cliente final dela
    effect(() => {
      if (!this.sessao.soCarteira() || this.clienteFinalId() !== null) {
        return;
      }
      const primeiro = this.bpo.clientesFinais()[0];
      if (primeiro !== undefined) {
        this.clienteFinalId.set(primeiro.id);
      }
    });
  }

  protected mudar(evento: Event): void {
    const valor = (evento.target as HTMLSelectElement).value;
    if (valor === '') {
      this.clienteFinalId.set(null);
      return;
    }
    this.clienteFinalId.set(Number(valor));
  }
}
