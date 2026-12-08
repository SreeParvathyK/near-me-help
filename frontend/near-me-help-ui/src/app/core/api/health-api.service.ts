// <copyright file="health-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';

export interface ApiHealthResponse {
  readonly status: 'running';
}

export interface DatabaseHealthResponse {
  readonly status: 'connected';
}

@Injectable({ providedIn: 'root' })
export class HealthApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  getApiHealth(): Observable<ApiHealthResponse> {
    return this.http.get<ApiHealthResponse>(`${this.config.baseUrl}/health`);
  }

  getDatabaseHealth(): Observable<DatabaseHealthResponse> {
    return this.http.get<DatabaseHealthResponse>(`${this.config.baseUrl}/health/database`);
  }
}
