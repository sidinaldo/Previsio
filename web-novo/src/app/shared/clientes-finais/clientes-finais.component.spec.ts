import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { ClientesFinaisComponent } from './clientes-finais.component';
import { erpDeTeste } from '../../core/erp-de-teste';

describe('ClientesFinaisComponent', () => {
  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem('previsio.sessao', JSON.stringify({
      token: 't', expiraEm: '2099-01-01T00:00:00Z',
      usuario: { id: 3, clienteId: 5, nome: 'Gestora', email: 'g@bpo.com', perfil: 'Gestor', ativo: true, ultimoAcessoEm: null, redeBpo: true }
    }));
  });

  it('lista com o uso, cadastra e troca para quem vão os alertas', async () => {
    TestBed.configureTestingModule({
      imports: [ClientesFinaisComponent],
      providers: [erpDeTeste(), provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    const fixture = TestBed.createComponent(ClientesFinaisComponent);
    fixture.autoDetectChanges();
    const http = TestBed.inject(HttpTestingController);
    const alfa = { id: 10, nome: 'Auto Peças Alfa', destinoAlertas: 'Bpo', ativo: true, quantidadeEmpresas: 2, quantidadeUsuarios: 1 };
    for (const pedido of http.match(r => r.url.endsWith('/clientes/5/clientes-finais'))) {
      pedido.flush([alfa]);
    }
    http.expectOne(r => r.url.endsWith('/clientes/5/bpo/uso'))
      .flush({ clientesFinaisAtivos: 1, cnpjsDeClientesFinais: 2, cnpjsSemClienteFinal: 1, cnpjsAtivos: 3 });
    await fixture.whenStable();
    const tela = fixture.nativeElement as HTMLElement;

    expect(tela.textContent).toContain('1 cliente final ativo');
    expect(tela.textContent).toContain('2 CNPJs deles');
    expect(tela.querySelectorAll('tbody tr').length).toBe(1);
    expect(tela.querySelector('tbody tr')!.textContent).toContain('Auto Peças Alfa');

    const campo = tela.querySelector('#cliente-final-nome') as HTMLInputElement;
    campo.value = 'Mercado Beta';
    campo.dispatchEvent(new Event('input'));
    (tela.querySelector('.pv-clientes-finais__novo button[type=submit]') as HTMLButtonElement).click();
    await fixture.whenStable();
    const criar = http.expectOne(r => r.method === 'POST' && r.url.endsWith('/clientes/5/clientes-finais'));
    expect(criar.request.body).toEqual({ nome: 'Mercado Beta', destinoAlertas: 'Bpo' });
    criar.flush({ id: 11, nome: 'Mercado Beta', destinoAlertas: 'Bpo', ativo: true, quantidadeEmpresas: 0, quantidadeUsuarios: 0 });
    await fixture.whenStable();
    expect(tela.textContent).toContain('Cliente final Mercado Beta cadastrado.');

    const destino = tela.querySelector('tbody select') as HTMLSelectElement;
    destino.selectedIndex = 2;
    destino.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    const alterar = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/clientes/5/clientes-finais/10'));
    expect(alterar.request.body).toEqual({ destinoAlertas: 'Ambos' });
  });
});
