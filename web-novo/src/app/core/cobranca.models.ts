// Planos, assinatura no Asaas e faturas da rede. Situações e textos vêm prontos da API.

/** Plano vendido pela Soft.IO; limite nulo = sem limite. */
export interface Plano {
  id: number;
  nome: string;
  precoMensal: number;
  limiteCnpjs: number | null;
  limiteUsuarios: number | null;
  limiteClientesFinais: number | null;
  /** Usuários dos clientes finais do BPO, à parte de limiteUsuarios. */
  limiteAcessosClientesFinais: number | null;
  ativo: boolean;
  /** Quantas redes usam o plano. */
  redes: number;
}

/** POST/PUT /api/planos (só o admin). Limite vazio = sem limite. */
export interface DadosPlano {
  nome: string;
  precoMensal: number;
  limiteCnpjs: number | null;
  limiteUsuarios: number | null;
  limiteClientesFinais: number | null;
  /** Usuários dos clientes finais do BPO, à parte de limiteUsuarios. */
  limiteAcessosClientesFinais: number | null;
  ativo: boolean;
}

/** Quanto a rede usa de um limite; noLimite = novos cadastros são recusados. */
export interface UsoPlano {
  nome: string;
  usados: number;
  limite: number | null;
  acimaDoLimite: boolean;
  noLimite: boolean;
}

export interface AssinaturaRede {
  id: number;
  planoNome: string;
  valor: number;
  situacao: 'AguardandoPagamento' | 'Ativa' | 'Inadimplente' | 'Cancelada';
  situacaoTexto: string;
  inadimplenteDesde: string | null;
  pagaAte: string | null;
  criadaEm: string;
  canceladaEm: string | null;
  pagadorEmail: string;
}

export interface FaturaRede {
  id: number;
  valor: number;
  vencimento: string;
  situacao: 'Pendente' | 'Paga' | 'Vencida' | 'Cancelada' | 'Estornada';
  situacaoTexto: string;
  pagaEm: string | null;
  /** Página de pagamento do Asaas (só nas em aberto e vencidas). */
  linkPagamento: string | null;
}

/** "Inadimplente", "Cancelada" ou "TesteEncerrado": por que a rede parou de ser processada. */
export type MotivoBloqueio = 'TesteEncerrado' | 'Inadimplente' | 'Cancelada';

/** GET /api/clientes/{id}/plano: plano, uso, cobrança e últimas faturas. */
export interface MeuPlano {
  clienteId: number;
  redeNome: string;
  plano: Plano | null;
  contrato: string;
  testeUltimoDia: string | null;
  bloqueio: MotivoBloqueio | null;
  bloqueadaDesde: string | null;
  somenteLeituraAte: string | null;
  exclusaoLiberada: boolean;
  uso: UsoPlano[];
  avisoLimite: string | null;
  assinatura: AssinaturaRede | null;
  faturas: FaturaRede[];
  gatewayConfigurado: boolean;
  podeCriarAssinatura: boolean;
  podeCancelarAssinatura: boolean;
}

/** POST /api/clientes/{id}/assinatura (admin). */
export interface NovaAssinatura {
  planoId: number;
  pagadorDocumento: string;
  pagadorEmail: string;
  /** yyyy-MM-dd; vazio = hoje. */
  primeiroVencimento: string | null;
}

/** Selo da situação da assinatura (o texto vem da API). */
export function classeSituacaoAssinatura(situacao: AssinaturaRede['situacao']): string {
  if (situacao === 'Ativa') {
    return 'badge badge-success';
  }
  if (situacao === 'Inadimplente') {
    return 'badge badge-danger';
  }
  if (situacao === 'Cancelada') {
    return 'badge badge-default';
  }
  return 'badge badge-info';
}

export function classeSituacaoFatura(situacao: FaturaRede['situacao']): string {
  if (situacao === 'Paga') {
    return 'badge badge-success';
  }
  if (situacao === 'Vencida') {
    return 'badge badge-danger';
  }
  if (situacao === 'Pendente') {
    return 'badge badge-warning';
  }
  return 'badge badge-default';
}
