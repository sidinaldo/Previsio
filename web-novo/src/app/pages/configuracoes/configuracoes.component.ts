import { Component, ElementRef, inject } from '@angular/core';
import { afterNextRender } from '@angular/core';
import { ActivatedRoute } from '@angular/router';

import { SessaoService } from '../../core/sessao.service';
import { AlertasVencimentoComponent } from '../../shared/alertas-vencimento/alertas-vencimento.component';
import { CategoriasComponent } from '../../shared/categorias/categorias.component';
import { ConferenciaBlingComponent } from '../../shared/conferencia-bling/conferencia-bling.component';
import { FluxoCaixaComponent } from '../../shared/fluxo-caixa/fluxo-caixa.component';
import { FormasPagamentoComponent } from '../../shared/formas-pagamento/formas-pagamento.component';
import { MeuWhatsAppComponent } from '../../shared/meu-whatsapp/meu-whatsapp.component';
import { ResumoSemanalComponent } from '../../shared/resumo-semanal/resumo-semanal.component';
import { ClientesFinaisComponent } from '../../shared/clientes-finais/clientes-finais.component';
import { ConfiguracaoFilaComponent } from '../../shared/configuracao-fila/configuracao-fila.component';
import { LimiteDesvioComponent } from '../../shared/limite-desvio/limite-desvio.component';
import { BpoService } from '../../core/bpo.service';

/**
 * Configurações da rede escolhida no topo: conferência com o Bling, fluxo de caixa, categorias,
 * formas de pagamento, avisos de vencimento e resumo por e-mail. Cada seção salva sozinha.
 * No fim, "Meu WhatsApp", que é de quem está logado.
 */
@Component({
  selector: 'app-configuracoes',
  imports: [
    ConferenciaBlingComponent, FluxoCaixaComponent, CategoriasComponent, FormasPagamentoComponent, AlertasVencimentoComponent,
    ResumoSemanalComponent, ClientesFinaisComponent, ConfiguracaoFilaComponent, LimiteDesvioComponent, MeuWhatsAppComponent
  ],
  template: `
    <div class="main-content">
      <div class="container-fluid">
        <div class="pv-config">
          <div class="pv-pagina__cabecalho">
            <div>
              <h1 class="pv-pagina__titulo">Configurações</h1>
              <p class="pv-pagina__subtitulo">Como o Previsio trabalha para esta rede. Cada seção salva sozinha.</p>
            </div>
          </div>
          @if (sessao.clienteId(); as id) {
            @if (bpo.ativo() && sessao.gereUsuarios()) {
              <app-clientes-finais id="clientes-finais" />
              <app-configuracao-fila id="fila" />
            }
            <!-- As configurações da rede toda são de quem vê todos os clientes finais -->
            @if (!sessao.soCarteira()) {
              <app-conferencia-bling [clienteId]="id" />
              <app-fluxo-caixa [clienteId]="id" />
            }
            <app-categorias id="categorias" [clienteId]="id" />
            <app-formas-pagamento id="formas-pagamento" [clienteId]="id" />
            @if (!sessao.soCarteira()) {
              <app-alertas-vencimento [clienteId]="id" />
              <app-resumo-semanal [clienteId]="id" />
            }
            @if (sessao.gereUsuarios()) {
              <app-limite-desvio id="limite-desvio" />
            }
          } @else {
            <div class="card"><div class="card-body"><p class="pv-formulario__ajuda">Escolha um cliente no topo da tela.</p></div></div>
          }
          <!-- Do usuário logado, não da rede: o número e o consentimento são de cada pessoa -->
          <app-meu-whatsapp />
        </div>
      </div>
    </div>
  `
})
export class ConfiguracoesComponent {
  readonly sessao = inject(SessaoService);
  readonly bpo = inject(BpoService);
  private readonly elemento = inject(ElementRef);

  constructor() {
    // Do painel ("Configurar categorias"): /pages/configuracoes#categorias rola até a seção
    const ancora = inject(ActivatedRoute).snapshot.fragment;
    if (ancora) {
      afterNextRender(() => this.rolarAte(ancora, 0));
    }
  }

  // Espera a seção terminar de carregar (senão ela muda de lugar depois de rolar)
  private rolarAte(ancora: string, tentativa: number): void {
    const raiz = this.elemento.nativeElement as HTMLElement;
    const secao = raiz.querySelector('#' + ancora) as HTMLElement | null;
    let pronta = false;
    if (secao !== null) {
      const carregando = (secao.textContent ?? '').includes('Carregando...');
      pronta = tentativa >= 20 || !carregando;
    }
    if (pronta && secao !== null) {
      secao.scrollIntoView({ block: 'start' });
      return;
    }
    if (tentativa < 20) {
      setTimeout(() => this.rolarAte(ancora, tentativa + 1), 150);
    }
  }
}
