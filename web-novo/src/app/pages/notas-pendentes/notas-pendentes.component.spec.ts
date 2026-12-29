import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, Subject, of } from 'rxjs';

import { SEM_CLIENTE_FINAL } from '../../core/bpo.service';
import { bpoDeTeste, provideBpoDeTeste } from '../../core/bpo-de-teste';
import { erpDeTeste } from '../../core/erp-de-teste';
import { ClienteFinal, Nota, NotaSoPdf } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { NotasPendentesComponent } from './notas-pendentes.component';

const CLIENTES_FINAIS = [{ id: 10, nome: 'Auto Peças Alfa', ativo: true }] as ClienteFinal[];
const SO_PDF = [{ id: 1, remetente: 'fornecedor@teste.com', situacao: 'SemChave', recebidaEm: '2026-12-01T10:00:00Z' }] as NotaSoPdf[];
const AVISO_PDF = 'Esta lista mostra todos os clientes finais';

function nota(id: number, fornecedor: string): Nota {
  return { id, fornecedor, numero: String(id), status: 'Erro', valorTotal: 100, recebidaEm: '2026-12-01T10:00:00Z' } as Nota;
}

async function montar(ativo: boolean, embutido = false) {
  const bpo = bpoDeTeste(ativo, ativo ? CLIENTES_FINAIS : []);
  const api = {
    obterNotasPendentes: vi.fn((_empresaId?: number, _clienteFinalId?: number | null): Observable<Nota[]> => of([])),
    obterNotasSoPdf: vi.fn(() => of(SO_PDF)),
    exportarNotas: vi.fn()
  };
  TestBed.configureTestingModule({
    imports: [NotasPendentesComponent],
    providers: [erpDeTeste(), provideRouter([]), provideBpoDeTeste(bpo),
      { provide: PrevisioService, useValue: api },
      { provide: SessaoService, useValue: { clienteId: signal(5), ehAdmin: signal(false), somenteConsulta: signal(false), soCarteira: signal(false) } }
    ]
  });
  const fixture = TestBed.createComponent(NotasPendentesComponent);
  if (embutido) {
    fixture.componentRef.setInput('empresaId', 3);
    fixture.componentRef.setInput('embutido', true);
  }
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { fixture, bpo, api, tela: fixture.nativeElement as HTMLElement };
}

describe('Notas pendentes: filtro de cliente final do BPO', () => {
  it('o BPO escolhe o cliente final: a lista recarrega na página 1 e a exportação leva o mesmo filtro', async () => {
    const { fixture, bpo, api, tela } = await montar(true);
    expect(tela.querySelector('#pv-cliente-final')).not.toBeNull();
    expect(api.obterNotasPendentes).toHaveBeenLastCalledWith(undefined, null);
    expect(tela.textContent).not.toContain(AVISO_PDF);

    fixture.componentInstance.pagina.set(2);
    bpo.escolher(10);
    await fixture.whenStable();

    expect(api.obterNotasPendentes).toHaveBeenLastCalledWith(undefined, 10);
    expect(fixture.componentInstance.pagina()).toBe(1);
    expect(tela.textContent).toContain('Nenhuma nota pendente neste filtro de cliente final.');
    expect(tela.textContent).toContain(AVISO_PDF);
    fixture.componentInstance.exportar();
    expect(api.exportarNotas).toHaveBeenLastCalledWith(expect.objectContaining({ clienteFinalId: 10 }));
  });

  it('"Sem cliente final" (0) também filtra', async () => {
    const { fixture, bpo, api } = await montar(true);
    bpo.escolher(SEM_CLIENTE_FINAL);
    await fixture.whenStable();
    expect(api.obterNotasPendentes).toHaveBeenLastCalledWith(undefined, 0);
  });

  it('a resposta atrasada do filtro anterior não substitui a do atual', async () => {
    const { fixture, bpo, api } = await montar(true);
    const antiga = new Subject<Nota[]>();
    api.obterNotasPendentes.mockReturnValueOnce(antiga).mockReturnValueOnce(of([nota(2, 'Atual')]));
    bpo.escolher(10);
    await fixture.whenStable();
    bpo.escolher(SEM_CLIENTE_FINAL);
    await fixture.whenStable();
    antiga.next([nota(1, 'Antiga')]);
    expect(fixture.componentInstance.notas().map(item => item.fornecedor)).toEqual(['Atual']);
  });

  it('rede comum não vê o seletor nem manda cliente final', async () => {
    const { api, tela } = await montar(false);
    expect(tela.querySelector('#pv-cliente-final')).toBeNull();
    expect(api.obterNotasPendentes).toHaveBeenLastCalledWith(undefined, null);
  });

  it('dentro da tela da empresa, o cliente final escolhido em outra tela não interfere', async () => {
    const { fixture, bpo, api, tela } = await montar(true, true);
    bpo.escolher(10);
    await fixture.whenStable();
    expect(tela.querySelector('#pv-cliente-final')).toBeNull();
    expect(api.obterNotasPendentes).toHaveBeenLastCalledWith(3, null);
  });
});
