import { Component } from '@angular/core';

import { MeuWhatsAppComponent } from '../../shared/meu-whatsapp/meu-whatsapp.component';

/**
 * Tela do usuário de cliente final de BPO, que não abre Configurações: cadastra o próprio número e
 * autoriza os avisos. Os demais usuários têm a mesma seção no fim de Configurações.
 */
@Component({
  selector: 'app-meu-whatsapp-pagina',
  imports: [MeuWhatsAppComponent],
  template: `
    <div class="main-content">
      <div class="container-fluid">
        <div class="pv-config">
          <div class="pv-pagina__cabecalho">
            <div>
              <h1 class="pv-pagina__titulo">Avisos no WhatsApp</h1>
              <p class="pv-pagina__subtitulo">Receba os vencimentos e o resumo da sua empresa no seu número</p>
            </div>
          </div>
          <app-meu-whatsapp [doClienteFinal]="true" />
        </div>
      </div>
    </div>
  `
})
export class MeuWhatsAppPaginaComponent {}
