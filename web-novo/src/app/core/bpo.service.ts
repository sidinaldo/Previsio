import { Injectable, computed, effect, inject, signal } from '@angular/core';

import { ClienteFinal, Empresa } from './previsio.models';
import { ClientesService } from './clientes.service';
import { PrevisioService } from './previsio.service';
import { SessaoService } from './sessao.service';

/** Valor do filtro para as empresas do BPO ainda sem cliente final (o mesmo da API). */
export const SEM_CLIENTE_FINAL = 0;

/**
 * Empresas do cliente final escolhido (nulo = todas; SEM_CLIENTE_FINAL = as que ainda não têm dono),
 * para o filtro de empresa das listas não oferecer CNPJ de outro cliente final.
 */
export function empresasDoClienteFinal(empresas: Empresa[], clienteFinalId: number | null): Empresa[] {
  if (clienteFinalId === null) {
    return empresas;
  }
  if (clienteFinalId === SEM_CLIENTE_FINAL) {
    return empresas.filter(empresa => empresa.clienteFinalId === null || empresa.clienteFinalId === undefined);
  }
  return empresas.filter(empresa => empresa.clienteFinalId === clienteFinalId);
}

/**
 * Modo BPO no painel: se a rede aberta é BPO, a lista dos clientes finais dela e qual o
 * usuário do BPO escolheu para o painel e o dossiê (nulo = todos, um total por cliente final).
 * Quem decide é a API: o usuário da rede recebe redeBpo no login e o admin, cliente.ehBpo na
 * lista de clientes. Rede comum e usuário de cliente final não veem nada disto.
 */
@Injectable({ providedIn: 'root' })
export class BpoService {
  private readonly sessao = inject(SessaoService);
  private readonly clientes = inject(ClientesService);
  private readonly previsio = inject(PrevisioService);

  /** A rede aberta é BPO e quem está vendo é o BPO (ou o admin). */
  readonly ativo = computed(() => {
    const usuario = this.sessao.usuario();
    if (!usuario || this.sessao.somenteConsulta()) {
      return false;
    }
    if (this.sessao.ehAdmin()) {
      const clienteId = this.sessao.clienteId();
      const cliente = this.clientes.lista().find(item => item.id === clienteId);
      return cliente?.ehBpo === true;
    }
    return usuario.redeBpo === true;
  });

  readonly clientesFinais = signal<ClienteFinal[]>([]);

  /** Cliente final escolhido no painel e no dossiê; nulo = todos, um total por cliente final. */
  readonly escolhido = signal<number | null>(null);

  readonly nomeEscolhido = computed(() => {
    const escolhido = this.escolhido();
    if (escolhido === null) {
      return null;
    }
    if (escolhido === SEM_CLIENTE_FINAL) {
      return 'Sem cliente final';
    }
    return this.clientesFinais().find(item => item.id === escolhido)?.nome ?? null;
  });

  constructor() {
    // Trocou a rede aberta: recarrega a lista e volta para "todos"
    let redeAnterior: number | null | undefined = undefined;
    effect(() => {
      const ativo = this.ativo();
      const rede = this.sessao.clienteId();
      if (redeAnterior !== undefined && redeAnterior !== rede) {
        this.escolhido.set(null);
      }
      redeAnterior = rede;
      if (ativo) {
        this.carregar();
      } else {
        this.clientesFinais.set([]);
      }
    });
  }

  carregar(): void {
    this.previsio.listarClientesFinais().subscribe({
      next: lista => this.clientesFinais.set(lista),
      error: () => this.clientesFinais.set([])
    });
  }

  escolher(clienteFinalId: number | null): void {
    this.escolhido.set(clienteFinalId);
  }
}
