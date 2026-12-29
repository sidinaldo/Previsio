import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { PlanosComponent } from './planos.component';

describe('PlanosComponent', () => {
  it('lista os planos e cadastra um novo com limite vazio = sem limite', async () => {
    TestBed.configureTestingModule({
      imports: [PlanosComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    const fixture = TestBed.createComponent(PlanosComponent);
    fixture.autoDetectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.url.endsWith('/planos')).flush([
      { id: 1, nome: 'Até 3 CNPJs', precoMensal: 149.9, limiteCnpjs: 3, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: null, ativo: true, redes: 2 }
    ]);
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;
    expect(tela.querySelectorAll('tbody tr').length).toBe(1);
    expect(tela.querySelector('tbody tr')!.textContent).toContain('Sem limite');

    const digitar = (id: string, valor: string) => {
      const campo = tela.querySelector(id) as HTMLInputElement;
      campo.value = valor;
      campo.dispatchEvent(new Event('input'));
    };
    digitar('#plano-nome', 'Até 10 CNPJs');
    digitar('#plano-preco', '249');
    digitar('#plano-cnpjs', '10');
    digitar('#plano-acessos-finais', '30');
    await fixture.whenStable();
    (tela.querySelector('.pv-plano__formulario button[type=submit]') as HTMLButtonElement).click();
    await fixture.whenStable();

    const criar = http.expectOne(r => r.method === 'POST' && r.url.endsWith('/planos'));
    expect(criar.request.body).toEqual({
      nome: 'Até 10 CNPJs', precoMensal: 249, limiteCnpjs: 10, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: 30, ativo: true
    });
    criar.flush({ id: 2, nome: 'Até 10 CNPJs', precoMensal: 249, limiteCnpjs: 10, limiteUsuarios: null, limiteClientesFinais: null, limiteAcessosClientesFinais: 30, ativo: true, redes: 0 });
    http.expectOne(r => r.method === 'GET' && r.url.endsWith('/planos')).flush([]);
    await fixture.whenStable();
    expect(tela.textContent).toContain('Plano Até 10 CNPJs salvo.');
  });
});
