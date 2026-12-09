import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { PrevisioService } from '../../core/previsio.service';
import { AlertasVencimentoComponent } from './alertas-vencimento.component';

describe('AlertasVencimentoComponent: WhatsApp', () => {
  async function montar(disponivel: boolean) {
    const api = {
      obterAlertasVencimento: vi.fn(() => of({
        avisoVencidasDias: 1, alertaDiarioAtivo: true, alertaDiarioHora: 9,
        whatsAppAtivo: false, whatsAppAntecedenciaDias: 1, whatsAppDisponivel: disponivel, whatsAppDestinatarios: 2
      })),
      alterarAlertasVencimento: vi.fn((_: number, dados: unknown) => of(dados)),
      enviarAlertaWhatsAppTeste: vi.fn(() => of(undefined)),
      enviarAlertaVencimentosTeste: vi.fn(() => of(undefined))
    };
    TestBed.configureTestingModule({ imports: [AlertasVencimentoComponent], providers: [{ provide: PrevisioService, useValue: api }] });
    const fixture = TestBed.createComponent(AlertasVencimentoComponent);
    fixture.componentRef.setInput('clienteId', 7);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, api, tela: fixture.nativeElement as HTMLElement };
  }

  it('liga o WhatsApp com 3 dias de antecedência e manda junto com o resto', async () => {
    const { fixture, api, tela } = await montar(true);
    expect(tela.textContent).toContain('2 pessoas agora');
    (tela.querySelector('#alerta-whatsapp') as HTMLInputElement).click();
    const antecedencia = tela.querySelector('#alerta-antecedencia') as HTMLSelectElement;
    await fixture.whenStable();
    antecedencia.value = '3';
    antecedencia.dispatchEvent(new Event('change'));
    (tela.querySelector('.btn-info') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.alterarAlertasVencimento).toHaveBeenCalledWith(7, {
      avisoVencidasDias: 1, alertaDiarioAtivo: true, alertaDiarioHora: 9, whatsAppAtivo: true, whatsAppAntecedenciaDias: 3
    });
  });

  it('teste vai para o WhatsApp de quem clicou', async () => {
    const { fixture, api, tela } = await montar(true);
    const botao = Array.from(tela.querySelectorAll('button')).find(b => b.textContent!.includes('meu WhatsApp')) as HTMLButtonElement;
    botao.click();
    await fixture.whenStable();
    expect(api.enviarAlertaWhatsAppTeste).toHaveBeenCalledWith(7);
    expect(tela.querySelector('.alert-success')!.textContent).toContain('WhatsApp');
  });

  it('servidor sem WhatsApp: avisa, esconde as opções e não manda os campos', async () => {
    const { fixture, api, tela } = await montar(false);
    expect(tela.querySelector('#alerta-whatsapp')).toBeNull();
    expect(tela.textContent).toContain('ainda não está ligado no servidor');
    (tela.querySelector('.btn-info') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(api.alterarAlertasVencimento).toHaveBeenCalledWith(7, { avisoVencidasDias: 1, alertaDiarioAtivo: true, alertaDiarioHora: 9 });
  });
});
