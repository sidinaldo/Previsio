import { TipoItemFila } from './previsio.models';

/** Tipos de pendência da fila do dia, na ordem da API, com o texto das telas. */
export const TIPOS_FILA: { tipo: TipoItemFila; titulo: string; icone: string; ajuda: string }[] = [
  { tipo: 'Conexoes', titulo: 'Conexões paradas', icone: 'link_off', ajuda: 'ERP desconectado, caixa de e-mail com erro, SEFAZ parada ou WhatsApp sem entregar' },
  { tipo: 'ContasVencidas', titulo: 'Contas vencidas', icone: 'event_busy', ajuda: 'Contas a pagar em aberto com vencimento passado' },
  { tipo: 'ContasHoje', titulo: 'Vencem hoje', icone: 'today', ajuda: 'Contas a pagar em aberto que vencem hoje' },
  { tipo: 'Notas', titulo: 'Notas para resolver', icone: 'pending_actions', ajuda: 'Notas que o Previsio não consegue lançar sozinho, inclusive as que chegaram só em PDF' },
  { tipo: 'ContasProximas', titulo: 'Próximos vencimentos', icone: 'event', ajuda: 'Contas a pagar dos próximos dias' },
  { tipo: 'CertificadoVencendo', titulo: 'Certificados perto de vencer', icone: 'verified_user', ajuda: 'Certificado A1 que vence em breve' }
];
