import { dataIso } from '../../core/filtro-contas';

/** Período padrão do DRE e do realizado × previsto: o mês atual (o mesmo do dossiê). */
export function mesAtual(hoje: Date = new Date()): { de: string; ate: string } {
  return {
    de: dataIso(new Date(hoje.getFullYear(), hoje.getMonth(), 1)),
    ate: dataIso(new Date(hoje.getFullYear(), hoje.getMonth() + 1, 0))
  };
}
