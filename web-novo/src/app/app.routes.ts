import { inject } from '@angular/core';
import { Routes } from '@angular/router';

import { SessaoService } from './core/sessao.service';

export const routes: Routes = [
  {
    path: '',
    redirectTo: () => inject(SessaoService).telaInicial(),
    pathMatch: 'full'
  },
  {
    // Todas as telas; cada uma define seu layout em pages.routes.ts
    path: 'pages',
    loadChildren: () => import('./pages/pages.routes').then(m => m.PAGES_ROUTES)
  },
  {
    path: '**',
    redirectTo: 'pages/painel'
  }
];
