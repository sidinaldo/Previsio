import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ConfiguracaoFila } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { ConfiguracaoFilaComponent } from './configuracao-fila.component';

describe('ConfiguracaoFilaComponent', () => {
  it('tira um tipo, muda os dias e salva', async () => {
    const dados: ConfiguracaoFila = { tipos: ['Conexoes', 'Notas'], diasContas: 1, diasCertificado: 30, telaInicial: false };
    const alterar = vi.fn((d: ConfiguracaoFila) => of(d));
    TestBed.configureTestingModule({
      imports: [ConfiguracaoFilaComponent],
      providers: [{ provide: PrevisioService, useValue: { obterConfiguracaoFila: () => of(dados), alterarConfiguracaoFila: alterar } }]
    });
    const fixture = TestBed.createComponent(ConfiguracaoFilaComponent);
    fixture.autoDetectChanges();
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;
    expect((tela.querySelector('#fila-ContasHoje') as HTMLInputElement).checked).toBe(false);

    (tela.querySelector('#fila-Notas') as HTMLInputElement).click();
    await fixture.whenStable();
    const dias = tela.querySelector('#fila-dias-contas') as HTMLInputElement;
    dias.value = '5';
    dias.dispatchEvent(new Event('input'));
    (tela.querySelector('#fila-tela-inicial') as HTMLInputElement).click();
    await fixture.whenStable();
    (tela.querySelector('button[type=submit]') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(alterar).toHaveBeenCalledWith({ tipos: ['Conexoes'], diasContas: 5, diasCertificado: 30, telaInicial: true });
    expect(tela.querySelector('.alert-success')?.textContent).toContain('Fila do dia salva.');
  });
});
