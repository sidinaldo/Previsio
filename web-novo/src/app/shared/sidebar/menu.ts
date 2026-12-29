// Itens do menu lateral, separados em grupos, na ordem em que aparecem

export interface ItemMenu {
  path: string;
  title: string;
  // Título para o admin, que vê a tela da rede escolhida na barra do topo (ex.: "Plano da rede")
  tituloAdmin?: string;
  // Nome do ícone do Material Icons
  icone: string;
  // Escondido de quem não é admin
  somenteAdmin?: boolean;
  // Só para o admin e o gestor da rede
  somenteGestao?: boolean;
  // Mostra ao lado o número de notas pendentes
  contaPendentes?: boolean;
  // Tela de consulta: a única que o usuário de cliente final de BPO vê
  consulta?: boolean;
  // Só para o usuário de cliente final de BPO (os demais têm a mesma opção em Configurações)
  somenteConsulta?: boolean;
  // Só com uma rede BPO aberta
  somenteBpo?: boolean;
}

export interface GrupoMenu {
  titulo: string;
  itens: ItemMenu[];
}

export const MENU: GrupoMenu[] = [
  {
    titulo: 'Financeiro',
    itens: [
      { path: '/pages/painel', title: 'Painel', icone: 'dashboard', consulta: true },
      { path: '/pages/fila', title: 'Fila do dia', icone: 'checklist', somenteBpo: true },
      { path: '/pages/contas-pagar', title: 'Contas a pagar', icone: 'payments', consulta: true },
      { path: '/pages/contas-receber', title: 'Contas a receber', icone: 'savings', consulta: true },
      { path: '/pages/relatorios', title: 'Relatórios', icone: 'summarize', consulta: true }
    ]
  },
  {
    titulo: 'Notas',
    itens: [
      { path: '/pages/notas-recebidas', title: 'Notas recebidas', icone: 'receipt_long', consulta: true },
      { path: '/pages/notas-pendentes', title: 'Notas pendentes', icone: 'pending_actions', contaPendentes: true, consulta: true }
    ]
  },
  {
    titulo: 'Configuração',
    itens: [
      { path: '/pages/empresas', title: 'Empresas', icone: 'store' },
      { path: '/pages/usuarios', title: 'Usuários', icone: 'manage_accounts', somenteGestao: true },
      { path: '/pages/meu-plano', title: 'Meu plano', tituloAdmin: 'Plano da rede', icone: 'receipt', somenteGestao: true },
      { path: '/pages/configuracoes', title: 'Configurações', icone: 'tune' },
      { path: '/pages/meu-whatsapp', title: 'Avisos no WhatsApp', icone: 'chat', consulta: true, somenteConsulta: true }
    ]
  },
  {
    // Telas da equipe Soft.IO
    titulo: 'Administração',
    itens: [
      { path: '/pages/clientes', title: 'Clientes', icone: 'groups', somenteAdmin: true },
      { path: '/pages/planos', title: 'Planos', icone: 'sell', somenteAdmin: true },
      { path: '/pages/configuracoes-saas', title: 'Configurações do SaaS', icone: 'settings_applications', somenteAdmin: true },
      { path: '/pages/saude', title: 'Saúde', icone: 'monitor_heart', somenteAdmin: true },
      // Fora do menu do cliente, mas a tela continua aberta: o histórico da nota e o aviso de caixa com erro levam até ela
      { path: '/pages/falhas', title: 'Falhas', icone: 'error_outline', somenteAdmin: true }
    ]
  }
];

/**
 * Grupos que o usuário pode ver: os itens somenteAdmin só para o admin, os somenteGestao
 * para o admin e o gestor da rede; com somenteConsulta (usuário de cliente final de BPO, flag da
 * API), só as telas de consulta. Um grupo sem nenhum item visível não aparece. O admin vê o
 * tituloAdmin no lugar do title, quando o item tem um.
 */
export function gruposVisiveis(
  grupos: GrupoMenu[] | undefined, ehAdmin: boolean, gereUsuarios: boolean, somenteConsulta = false, bpo = false
): GrupoMenu[] {
  if (!grupos) {
    return [];
  }
  const visiveis: GrupoMenu[] = [];
  for (const grupo of grupos) {
    let itens = grupo.itens;
    if (!ehAdmin) {
      itens = itens.filter(item => !item.somenteAdmin);
    } else {
      itens = itens.map(item => {
        if (item.tituloAdmin) {
          return { ...item, title: item.tituloAdmin };
        }
        return item;
      });
    }
    if (!gereUsuarios) {
      itens = itens.filter(item => !item.somenteGestao);
    }
    if (somenteConsulta) {
      itens = itens.filter(item => item.consulta === true);
    } else {
      itens = itens.filter(item => item.somenteConsulta !== true);
    }
    if (!bpo) {
      itens = itens.filter(item => item.somenteBpo !== true);
    }
    if (itens.length > 0) {
      visiveis.push({ titulo: grupo.titulo, itens: itens });
    }
  }
  return visiveis;
}

/** Texto do número ao lado do item: nada quando é zero, "99+" acima de 99. */
export function textoContador(total: number | null): string {
  if (total === null || total <= 0) {
    return '';
  }
  if (total > 99) {
    return '99+';
  }
  return String(total);
}
