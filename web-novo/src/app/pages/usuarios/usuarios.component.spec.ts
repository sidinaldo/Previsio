import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';

import { bpoDeTeste, provideBpoDeTeste } from '../../core/bpo-de-teste';
import { ClienteFinal, Usuario } from '../../core/previsio.models';
import { UsuariosComponent } from './usuarios.component';

const FINAIS: ClienteFinal[] = [
  { id: 10, nome: 'Auto Peças Alfa', destinoAlertas: 'Bpo', ativo: true, quantidadeEmpresas: 2, quantidadeUsuarios: 0 },
  { id: 11, nome: 'Mercado Beta', destinoAlertas: 'Bpo', ativo: true, quantidadeEmpresas: 2, quantidadeUsuarios: 0 }
];

function usuario(dados: Partial<Usuario>): Usuario {
  return { id: 8, clienteId: 5, nome: 'Analista', email: 'an@bpo.com', perfil: 'Cliente', ativo: true, ultimoAcessoEm: null, ...dados };
}

describe('UsuariosComponent: carteira por operador', () => {
  async function abrir(bpo: boolean, lista: Usuario[]) {
    localStorage.clear();
    localStorage.setItem('previsio.sessao', JSON.stringify({
      token: 't', expiraEm: '2099-01-01T00:00:00Z', usuario: usuario({ id: 3, nome: 'Gestora', perfil: 'Gestor', redeBpo: bpo })
    }));
    const servico = { ...bpoDeTeste(bpo, FINAIS), carregar: () => undefined };
    TestBed.configureTestingModule({
      imports: [UsuariosComponent],
      providers: [provideBpoDeTeste(servico), provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    const fixture = TestBed.createComponent(UsuariosComponent);
    fixture.autoDetectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(r => r.method === 'GET' && r.url.endsWith('/usuarios')).flush(lista);
    await fixture.whenStable();
    return { fixture, http, tela: fixture.nativeElement as HTMLElement, componente: fixture.componentInstance };
  }

  it('liga a carteira do analista com o cliente final marcado', async () => {
    const analista = usuario({ soCarteira: false, carteira: [] });
    const { fixture, http, tela, componente } = await abrir(true, [analista]);
    componente.editar(analista);
    await fixture.whenStable();
    expect(tela.querySelector('.pv-acesso')).toBeNull();

    const acesso = tela.querySelector('#usuario-acesso') as HTMLSelectElement;
    acesso.selectedIndex = 1;
    acesso.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    componente.salvar();
    await fixture.whenStable();
    expect(tela.textContent).toContain('Escolha ao menos um cliente final');
    http.expectNone(r => r.method === 'PUT');

    const caixas = tela.querySelectorAll<HTMLInputElement>('.pv-acesso input[type=checkbox]');
    expect(caixas.length).toBe(2);
    caixas[1].click();
    componente.salvar();
    const pedido = http.expectOne(r => r.method === 'PUT' && r.url.endsWith('/usuarios/8'));
    expect(pedido.request.body).toEqual({ nome: 'Analista', soCarteira: true, carteira: [11] });
    pedido.flush(usuario({ soCarteira: true, carteira: [11] }));
    await fixture.whenStable();
    expect(tela.querySelector('tbody')!.textContent).toContain('Só a carteira: Mercado Beta');
  });

  it('gestor e usuário de cliente final não têm o campo Acesso; salvar sem mexer não envia a carteira', async () => {
    const analista = usuario({ soCarteira: true, carteira: [11, 10] });
    const { fixture, http, tela, componente } = await abrir(true, [analista]);
    componente.editar(analista);
    await fixture.whenStable();
    componente.salvar();
    expect(http.expectOne(r => r.method === 'PUT').request.body).toEqual({ nome: 'Analista' });

    componente.trocarPerfil('Gestor');
    await fixture.whenStable();
    expect(tela.querySelector('#usuario-acesso')).toBeNull();
    componente.trocarPerfil('Cliente');
    componente.clienteFinalId.set(10);
    await fixture.whenStable();
    expect(tela.querySelector('#usuario-acesso')).toBeNull();
  });

  it('rede comum não vê nada de carteira', async () => {
    const { fixture, tela, componente } = await abrir(false, [usuario({})]);
    componente.abrirNovo();
    await fixture.whenStable();
    expect(tela.querySelector('#usuario-acesso')).toBeNull();
  });
});
