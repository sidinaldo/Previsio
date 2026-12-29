import { GrupoMenu, MENU, gruposVisiveis, textoContador } from './menu';

describe('menu lateral', () => {
  const grupos: GrupoMenu[] = [
    {
      titulo: 'Financeiro',
      itens: [{ path: '/pages/painel', title: 'Painel', icone: 'dashboard' }]
    },
    {
      titulo: 'Administração',
      itens: [
        { path: '/pages/clientes', title: 'Clientes', icone: 'groups', somenteAdmin: true },
        { path: '/pages/usuarios', title: 'Usuários', icone: 'manage_accounts', somenteGestao: true }
      ]
    }
  ];

  function caminhos(lista: GrupoMenu[]): string[] {
    return lista.flatMap(g => g.itens.map(i => i.path));
  }

  it('admin vê todos os grupos e itens', () => {
    expect(gruposVisiveis(grupos, true, true).map(g => g.titulo)).toEqual(['Financeiro', 'Administração']);
    expect(caminhos(gruposVisiveis(grupos, true, true))).toEqual(['/pages/painel', '/pages/clientes', '/pages/usuarios']);
  });

  it('gestor vê os itens somenteGestao, mas não os somenteAdmin', () => {
    expect(caminhos(gruposVisiveis(grupos, false, true))).toEqual(['/pages/painel', '/pages/usuarios']);
  });

  it('usuário comum não vê os itens somenteAdmin nem somenteGestao, nem o grupo que ficou vazio', () => {
    const visiveis = gruposVisiveis(grupos, false, false);
    expect(visiveis.map(g => g.titulo)).toEqual(['Financeiro']);
    expect(caminhos(visiveis)).toEqual(['/pages/painel']);
  });

  it('usuário de cliente final de BPO (só consulta) vê só as telas de consulta', () => {
    expect(caminhos(gruposVisiveis(MENU, false, false, true))).toEqual([
      '/pages/painel', '/pages/contas-pagar', '/pages/contas-receber', '/pages/relatorios',
      '/pages/notas-recebidas', '/pages/notas-pendentes', '/pages/meu-whatsapp'
    ]);
  });

  it('sem a flag de consulta (rede comum e BPO) o menu continua igual', () => {
    expect(caminhos(gruposVisiveis(MENU, false, false, false))).toEqual(caminhos(gruposVisiveis(MENU, false, false)));
    expect(caminhos(gruposVisiveis(MENU, false, false))).toContain('/pages/configuracoes');
    expect(caminhos(gruposVisiveis(MENU, false, false))).not.toContain('/pages/meu-whatsapp');
  });

  it('a fila do dia só aparece com uma rede BPO aberta e nunca para o cliente final', () => {
    expect(caminhos(gruposVisiveis(MENU, false, false, false, true))).toContain('/pages/fila');
    expect(caminhos(gruposVisiveis(MENU, true, true))).not.toContain('/pages/fila');
    expect(caminhos(gruposVisiveis(MENU, false, false, true, true))).not.toContain('/pages/fila');
  });

  it('admin vê "Plano da rede" e o gestor continua com "Meu plano"', () => {
    const titulo = (visiveis: GrupoMenu[]) =>
      visiveis.flatMap(g => g.itens).find(i => i.path === '/pages/meu-plano')?.title;

    expect(titulo(gruposVisiveis(MENU, true, true))).toBe('Plano da rede');
    expect(titulo(gruposVisiveis(MENU, false, true))).toBe('Meu plano');
    // O menu original não muda
    expect(MENU.flatMap(g => g.itens).find(i => i.path === '/pages/meu-plano')?.title).toBe('Meu plano');
  });

  it('lista vazia não quebra', () => {
    expect(gruposVisiveis(undefined, false, false)).toEqual([]);
  });

  it('menu real do gestor: Usuários em Configuração, sem o grupo Administração', () => {
    const visiveis = gruposVisiveis(MENU, false, true);
    expect(visiveis.map(g => g.titulo)).toEqual(['Financeiro', 'Notas', 'Configuração']);
    expect(visiveis[2].itens.map(i => i.path)).toEqual(['/pages/empresas', '/pages/usuarios', '/pages/meu-plano', '/pages/configuracoes']);
  });

  it('menu real do usuário comum: Financeiro, Notas e Configuração, sem Usuários nem Falhas', () => {
    const visiveis = gruposVisiveis(MENU, false, false);
    expect(visiveis.map(g => g.titulo)).toEqual(['Financeiro', 'Notas', 'Configuração']);
    expect(caminhos(visiveis)).toEqual([
      '/pages/painel',
      '/pages/contas-pagar',
      '/pages/contas-receber',
      '/pages/relatorios',
      '/pages/notas-recebidas',
      '/pages/notas-pendentes',
      '/pages/empresas',
      '/pages/configuracoes'
    ]);
  });

  it('menu real do admin termina com o grupo Administração', () => {
    const visiveis = gruposVisiveis(MENU, true, true);
    expect(visiveis.map(g => g.titulo)).toEqual(['Financeiro', 'Notas', 'Configuração', 'Administração']);
    expect(visiveis[3].itens.map(i => i.path)).toEqual([
      '/pages/clientes', '/pages/planos', '/pages/configuracoes-saas', '/pages/saude',
      '/pages/falhas'
    ]);
  });

  it('só Notas pendentes mostra o número', () => {
    const comNumero = MENU.flatMap(g => g.itens).filter(i => i.contaPendentes).map(i => i.path);
    expect(comNumero).toEqual(['/pages/notas-pendentes']);
  });

  it('número do menu: vazio em zero, 99+ acima de 99', () => {
    expect(textoContador(null)).toBe('');
    expect(textoContador(0)).toBe('');
    expect(textoContador(3)).toBe('3');
    expect(textoContador(150)).toBe('99+');
  });
});
