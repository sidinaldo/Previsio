import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { SessaoService } from './sessao.service';

/**
 * Telas internas: sem login (ou com o token vencido) vai para a tela de entrada,
 * guardando a tela pedida para voltar a ela depois de entrar.
 */
export const exigirLogin: CanActivateFn = (_rota, estado) => {
  if (inject(SessaoService).estaLogado()) {
    return true;
  }
  return inject(Router).createUrlTree(['/pages/login'], { queryParams: { retorno: estado.url } });
};

/** Telas só do admin (Clientes): os demais voltam ao painel. */
export const somenteAdmin: CanActivateFn = () => {
  if (inject(SessaoService).ehAdmin()) {
    return true;
  }
  return inject(Router).createUrlTree(['/pages/painel']);
};

/** Telas do admin e do gestor da rede (Usuários). */
export const somenteGestao: CanActivateFn = () => {
  if (inject(SessaoService).gereUsuarios()) {
    return true;
  }
  return inject(Router).createUrlTree(['/pages/painel']);
};

/**
 * Telas de cadastro e configuração: o usuário de cliente final de BPO (só consulta, flag da API)
 * volta ao painel. A API recusa essas rotas para ele de qualquer jeito (403).
 */
export const foraDaConsulta: CanActivateFn = () => {
  if (!inject(SessaoService).somenteConsulta()) {
    return true;
  }
  return inject(Router).createUrlTree(['/pages/painel']);
};

/** Tela de login: quem já entrou vai direto para a tela inicial. */
export const somenteSemLogin: CanActivateFn = () => {
  const sessao = inject(SessaoService);
  if (sessao.estaLogado()) {
    return inject(Router).createUrlTree([sessao.telaInicial()]);
  }
  return true;
};
