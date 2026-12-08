// <copyright file="request-understanding-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';

export interface RequestUnderstandingResult {
  readonly matched: boolean;
  readonly categoryId: string | null;
  readonly serviceId: string | null;
  readonly categoryName: string | null;
  readonly serviceName: string | null;
  readonly problem: string;
  readonly urgency: 'Low' | 'Medium' | 'High' | 'Emergency' | null;
}

@Injectable({ providedIn: 'root' })
export class RequestUnderstandingApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  understand(request: string): Observable<RequestUnderstandingResult> {
    return this.http.post<RequestUnderstandingResult>(
      `${this.config.baseUrl}/ai/request-understanding`,
      { request },
    );
  }
}
