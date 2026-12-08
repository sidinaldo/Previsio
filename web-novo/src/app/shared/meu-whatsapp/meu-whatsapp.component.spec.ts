import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { PrevisioService } from '../../core/previsio.service';
import { MeuWhatsAppComponent } from './meu-whatsapp.component';

describe('MeuWhatsAppComponent', () => {
  async function montar() {
    const api = {
      obterMeuWhatsApp: vi.fn(() => of({ telefone: null, optIn: false, recebeAlertasDaRede: true })),
      alterarMeuWhatsApp: vi.fn(() => of({ telefone: '5584999990000', optIn: true, recebeAlertasDaRede: true }))
    };
    TestBed.configureTestingModule({ imports: [MeuWhatsAppComponent], providers: [{ provide: PrevisioService, useValue: api }] });
    const fixture = TestBed.createComponent(MeuWhatsAppComponent);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    return { fixture, api, tela: fixture.nativeElement as HTMLElement };
  }

  it('salva o número e a autorização da própria pessoa', async () => {
    const { fixture, api, tela } = await montar();
    const telefone = tela.querySelector('#meu-whatsapp-telefone') as HTMLInputElement;
    telefone.value = '(84) 99999-0000';
    telefone.dispatchEvent(new Event('input'));
    (tela.querySelector('#meu-whatsapp-optin') as HTMLInputElement).click();
    (tela.querySelector('.btn-info') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.alterarMeuWhatsApp).toHaveBeenCalledWith({ telefone: '(84) 99999-0000', optIn: true });
    expect((tela.querySelector('#meu-whatsapp-telefone') as HTMLInputElement).value).toBe('5584999990000');
    expect(tela.querySelector('.alert-success')!.textContent).toContain('vai receber');
  });
});
