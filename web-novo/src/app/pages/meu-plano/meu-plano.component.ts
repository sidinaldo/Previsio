import { Component, inject } from '@angular/core';

import { SessaoService } from '../../core/sessao.service';
import { PlanoRedeComponent } from '../../shared/plano-rede/plano-rede.component';

/**
 * "Meu plano" do dono da rede (gestor): plano, uso dos limites e faturas com o link de pagamento.
 * O admin vê a da rede escolhida, com o item "Plano da rede" no menu, e muda plano e assinatura na
 * tela do cliente.
 */
@Component({
  selector: 'app-meu-plano',
  imports: [PlanoRedeComponent],
  template: `
    <div class="main-content">
      <div class="container-fluid">
        @if (clienteId(); as id) {
          <app-plano-rede [clienteId]="id" />
        } @else {
          <p class="pv-formulario__ajuda">Escolha uma rede para ver o plano.</p>
        }
      </div>
    </div>
  `
})
export class MeuPlanoComponent {
  readonly clienteId = inject(SessaoService).clienteId;
}
