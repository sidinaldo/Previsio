import { Routes } from '@angular/router';

import { AdminLayoutComponent } from '../layouts/admin/admin-layout.component';
import { AuthLayoutComponent } from '../layouts/auth/auth-layout.component';
import { exigirLogin, foraDaConsulta, somenteAdmin, somenteGestao, somenteSemLogin } from '../core/autenticacao.guards';

/**
 * Todas as telas ficam em /pages/...
 * O layout é escolhido aqui: telas internas usam o admin (menu lateral) e exigem login,
 * a tela de login usa o de tela cheia.
 */
export const PAGES_ROUTES: Routes = [
  {
    path: '',
    component: AdminLayoutComponent,
    // canActivateChild confere o login também ao trocar de tela dentro do layout
    canActivate: [exigirLogin],
    canActivateChild: [exigirLogin],
    children: [
      {
        path: 'painel',
        loadComponent: () => import('./painel/painel.component').then(m => m.PainelComponent)
      },
      {
        path: 'fila',
        canActivate: [foraDaConsulta],
        loadComponent: () => import('./fila/fila.component').then(m => m.FilaComponent)
      },
      {
        path: 'contas-pagar',
        loadComponent: () => import('./contas-pagar/contas-pagar.component').then(m => m.ContasPagarComponent)
      },
      {
        path: 'contas-receber',
        loadComponent: () => import('./contas-receber/contas-receber.component').then(m => m.ContasReceberComponent)
      },
      {
        path: 'notas-recebidas',
        loadComponent: () => import('./notas-recebidas/notas-recebidas.component').then(m => m.NotasRecebidasComponent)
      },
      {
        path: 'notas-pendentes',
        loadComponent: () => import('./notas-pendentes/notas-pendentes.component').then(m => m.NotasPendentesComponent)
      },
      {
        path: 'falhas',
        canActivate: [foraDaConsulta],
        loadComponent: () => import('./falhas/falhas.component').then(m => m.FalhasComponent)
      },
      {
        path: 'empresas',
        canActivate: [foraDaConsulta],
        loadComponent: () => import('./empresas/empresas.component').then(m => m.EmpresasComponent)
      },
      {
        path: 'relatorios',
        loadComponent: () => import('./relatorios/relatorios.component').then(m => m.RelatoriosComponent)
      },
      {
        path: 'configuracoes',
        canActivate: [foraDaConsulta],
        loadComponent: () => import('./configuracoes/configuracoes.component').then(m => m.ConfiguracoesComponent)
      },
      {
        // Do usuário de cliente final, que não abre Configurações
        path: 'meu-whatsapp',
        loadComponent: () => import('./meu-whatsapp/meu-whatsapp-pagina.component').then(m => m.MeuWhatsAppPaginaComponent)
      },
      {
        path: 'empresas/:id',
        canActivate: [foraDaConsulta],
        loadComponent: () => import('./empresa-detalhe/empresa-detalhe.component').then(m => m.EmpresaDetalheComponent)
      },
      {
        path: 'clientes',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./clientes/clientes.component').then(m => m.ClientesComponent)
      },
      {
        path: 'clientes/:id',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./cliente-detalhe/cliente-detalhe.component').then(m => m.ClienteDetalheComponent)
      },
      {
        path: 'implantacao',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./implantacao/implantacao.component').then(m => m.ImplantacaoComponent)
      },
      {
        path: 'implantacao/:id',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./implantacao/implantacao.component').then(m => m.ImplantacaoComponent)
      },
      {
        path: 'usuarios',
        canActivate: [somenteGestao],
        loadComponent: () => import('./usuarios/usuarios.component').then(m => m.UsuariosComponent)
      },
      {
        path: 'planos',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./planos/planos.component').then(m => m.PlanosComponent)
      },
      {
        path: 'meu-plano',
        canActivate: [somenteGestao],
        loadComponent: () => import('./meu-plano/meu-plano.component').then(m => m.MeuPlanoComponent)
      },
      {
        // A caixa do Previsio virou a seção "Entrada de notas" das Configurações do SaaS
        path: 'caixa-previsio',
        redirectTo: 'configuracoes-saas'
      },
      {
        path: 'configuracoes-saas',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./configuracoes-saas/configuracoes-saas.component').then(m => m.ConfiguracoesSaasComponent)
      },
      {
        path: 'saude',
        canActivate: [somenteAdmin],
        loadComponent: () => import('./saude/saude.component').then(m => m.SaudeComponent)
      }
    ]
  },
  {
    path: '',
    component: AuthLayoutComponent,
    children: [
      {
        path: 'login',
        canActivate: [somenteSemLogin],
        loadComponent: () => import('./login/login.component').then(m => m.LoginComponent)
      },
      {
        path: 'esqueci-senha',
        canActivate: [somenteSemLogin],
        loadComponent: () => import('./esqueci-senha/esqueci-senha.component').then(m => m.EsqueciSenhaComponent)
      },
      {
        // Sem guarda: o link do e-mail pode ser aberto num navegador que já está logado
        path: 'redefinir-senha',
        loadComponent: () => import('./redefinir-senha/redefinir-senha.component').then(m => m.RedefinirSenhaComponent)
      }
    ]
  }
];
