import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';

import { bpoDeTeste, provideBpoDeTeste } from '../../core/bpo-de-teste';
import { Fila, ItemFila } from '../../core/previsio.models';
import { PrevisioService } from '../../core/previsio.service';
import { SessaoService } from '../../core/sessao.service';
import { FilaComponent } from './fila.component';

function item(tipo: ItemFila['tipo'], titulo: string, chaves: string[]): ItemFila {
  return {
    tipo, titulo, detalhe: '', link: '/pages/contas-pagar?empresaId=5&situacao=Vencidas', empresaId: 5, clienteFinalId: 1,
    clienteFinalNome: 'Auto Peças Alfa', quantidade: chaves.length, valor: 30, chaves, adiadoAte: null, motivo: null, adiadoPor: null
  };
}

async function montar(fila: Fila, ativo = true) {
  const api = {
    obterFila: vi.fn((_: number | null) => of(fila)),
    adiarFila: vi.fn((_c: string[], _a: string, _m: string) => of(true)),
    retomarFila: vi.fn((_: string[]) => of(true))
  };
  const bpo = bpoDeTeste(ativo);
  TestBed.configureTestingModule({
    imports: [FilaComponent],
    providers: [
      provideRouter([]), provideBpoDeTeste(bpo), { provide: PrevisioService, useValue: api },
      { provide: SessaoService, useValue: { soCarteira: () => false } }
    ]
  });
  const fixture = TestBed.createComponent(FilaComponent);
  fixture.autoDetectChanges();
  await fixture.whenStable();
  return { fixture, api, bpo, tela: fixture.nativeElement as HTMLElement };
}

describe('FilaComponent', () => {
  it('mostra os blocos em ordem, com o link filtrado, e recarrega ao trocar o cliente final', async () => {
    const notas = Array.from({ length: 12 }, (_, i) => item('Notas', 'NF ' + i, ['nota:' + i]));
    const { fixture, tela, api, bpo } = await montar({ itens: [...notas, item('ContasVencidas', '2 contas vencidas', ['a', 'b'])], adiados: [] });
    const titulos = Array.from(tela.querySelectorAll('.pv-fila__titulo')).map(t => t.textContent!.replace(/\s+/g, ' ').trim());
    expect(titulos[0]).toContain('Contas vencidas 1');
    expect(titulos[1]).toContain('Notas para resolver 12');
    expect(tela.querySelector('.pv-fila__acoes a')?.getAttribute('href')).toBe('/pages/contas-pagar?empresaId=5&situacao=Vencidas');

    expect(tela.querySelectorAll('.pv-fila__item').length).toBe(11);
    (tela.querySelector('.pv-fila__alternar') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(tela.querySelectorAll('.pv-fila__item').length).toBe(13);

    bpo.escolher(7);
    await fixture.whenStable();
    expect(api.obterFila).toHaveBeenLastCalledWith(7);
  });

  it('adia com data e motivo, todas as contas do item', async () => {
    const { fixture, tela, api } = await montar({ itens: [item('ContasVencidas', '2 contas vencidas', ['a', 'b'])], adiados: [] });
    (tela.querySelector('.pv-fila__acoes button') as HTMLButtonElement).click();
    await fixture.whenStable();
    const enviar = tela.querySelector('.pv-fila__adiar button[type=submit]') as HTMLButtonElement;
    expect(enviar.disabled).toBe(true);
    const motivo = tela.querySelector('#fila-motivo') as HTMLInputElement;
    motivo.value = 'Paga na sexta';
    motivo.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    api.adiarFila.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 400, error: 'Escolha outra data.' })));
    enviar.click();
    await fixture.whenStable();
    expect(tela.querySelector('.pv-fila__adiar [role=alert]')?.textContent).toContain('Escolha outra data.');
    enviar.click();
    await fixture.whenStable();

    expect(api.adiarFila).toHaveBeenLastCalledWith(['a', 'b'], fixture.componentInstance.primeiraData, 'Paga na sexta');
    expect(tela.querySelector('.alert-success')?.textContent).toContain('Adiado: 2 contas vencidas');
    expect(tela.querySelector('.pv-fila__adiar')).toBeNull();
    expect(api.obterFila).toHaveBeenCalledTimes(2);
  });

  it('mostra os adiados e devolve para a fila', async () => {
    const adiado = { ...item('Notas', 'NF 10', ['nota:10']), adiadoAte: '2026-12-31T00:00:00', motivo: 'Esperando o XML', adiadoPor: 'Gestora' };
    const { fixture, tela, api } = await montar({ itens: [], adiados: [adiado] });
    expect(tela.textContent).toContain('Nada na fila agora.');
    (tela.querySelector('[aria-label=Adiados] .pv-fila__alternar') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(tela.textContent).toContain('volta em 31/12/2026 · Esperando o XML (Gestora)');
    (tela.querySelector('[aria-label="Voltar para a fila: NF 10"]') as HTMLButtonElement).click();
    expect(api.retomarFila).toHaveBeenCalledWith(['nota:10']);
  });

  it('rede comum não busca a fila', async () => {
    const { tela, api } = await montar({ itens: [], adiados: [] }, false);
    expect(api.obterFila).not.toHaveBeenCalled();
    expect(tela.textContent).toContain('modo BPO');
  });
});
