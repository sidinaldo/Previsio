import { Component, computed, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { BpoService, SEM_CLIENTE_FINAL } from '../../core/bpo.service';
import { SessaoService } from '../../core/sessao.service';

/**
 * Escolha do cliente final no painel e no dossiê. Só aparece para o BPO (rede comum e usuário
 * de cliente final não veem): "Todos" mostra um total por cliente final, sem misturar.
 */
@Component({
  selector: 'app-seletor-cliente-final',
  imports: [FormsModule],
  template: `
    @if (bpo.ativo()) {
      <div class="pv-seletor-cliente-final">
        <label class="pv-formulario__rotulo" for="pv-cliente-final">Cliente final</label>
        <select id="pv-cliente-final" class="form-control" name="clienteFinal"
                [ngModel]="valor()" (ngModelChange)="mudar($event)">
          <option value="">Todos (um total por cliente final)</option>
          @for (clienteFinal of bpo.clientesFinais(); track clienteFinal.id) {
            <option [value]="clienteFinal.id">{{ clienteFinal.nome }}@if (!clienteFinal.ativo) { (desativado)}</option>
          }
          @if (!sessao.soCarteira()) {
            <option [value]="semClienteFinal">Sem cliente final</option>
          }
        </select>
      </div>
    }
  `
})
export class SeletorClienteFinalComponent {
  protected readonly bpo = inject(BpoService);
  protected readonly sessao = inject(SessaoService);
  protected readonly semClienteFinal = SEM_CLIENTE_FINAL;

  protected readonly valor = computed(() => {
    const escolhido = this.bpo.escolhido();
    if (escolhido === null) {
      return '';
    }
    return String(escolhido);
  });

  protected mudar(valor: string): void {
    if (valor === '' || valor === null) {
      this.bpo.escolher(null);
      return;
    }
    this.bpo.escolher(Number(valor));
  }
}
