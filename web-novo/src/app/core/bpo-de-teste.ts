import { Provider, signal } from '@angular/core';

import { BpoService } from './bpo.service';
import { ClienteFinal } from './previsio.models';

/** BpoService de mentira para os testes de tela: rede comum por padrão, ou BPO com os clientes finais dados. */
export function bpoDeTeste(ativo = false, clientesFinais: ClienteFinal[] = []) {
  const escolhido = signal<number | null>(null);
  return {
    ativo: signal(ativo),
    clientesFinais: signal(clientesFinais),
    escolhido,
    escolher: (clienteFinalId: number | null) => escolhido.set(clienteFinalId)
  };
}

export function provideBpoDeTeste(bpo = bpoDeTeste()): Provider {
  return { provide: BpoService, useValue: bpo };
}
