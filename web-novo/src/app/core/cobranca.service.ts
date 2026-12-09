import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { PREVISIO_CONFIG } from './previsio.config';
import { DadosPlano, MeuPlano, NovaAssinatura, Plano } from './cobranca.models';

/** Planos (admin), plano e faturas da rede, assinatura no Asaas. */
@Injectable({ providedIn: 'root' })
export class CobrancaService {
  private readonly http = inject(HttpClient);
  private readonly api = PREVISIO_CONFIG.apiUrl;

  listarPlanos(): Observable<Plano[]> {
    return this.http.get<Plano[]>(`${this.api}/planos`);
  }

  criarPlano(dados: DadosPlano): Observable<Plano> {
    return this.http.post<Plano>(`${this.api}/planos`, dados);
  }

  alterarPlano(planoId: number, dados: DadosPlano): Observable<Plano> {
    return this.http.put<Plano>(`${this.api}/planos/${planoId}`, dados);
  }

  /** Admin e gestor da própria rede. */
  meuPlano(clienteId: number): Observable<MeuPlano> {
    return this.http.get<MeuPlano>(`${this.api}/clientes/${clienteId}/plano`);
  }

  /** Plano sem assinatura no Asaas (contrato manual); nulo tira o plano. Admin. */
  definirPlano(clienteId: number, planoId: number | null): Observable<MeuPlano> {
    return this.http.put<MeuPlano>(`${this.api}/clientes/${clienteId}/plano`, { planoId: planoId });
  }

  criarAssinatura(clienteId: number, dados: NovaAssinatura): Observable<MeuPlano> {
    return this.http.post<MeuPlano>(`${this.api}/clientes/${clienteId}/assinatura`, dados);
  }

  cancelarAssinatura(clienteId: number): Observable<MeuPlano> {
    return this.http.delete<MeuPlano>(`${this.api}/clientes/${clienteId}/assinatura`);
  }
}
