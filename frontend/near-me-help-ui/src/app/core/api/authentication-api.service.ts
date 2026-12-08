// <copyright file="authentication-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BackendRole } from '../../workspace-navigation';
import { API_CONFIG } from './api-config';

export interface LoginRequest {
  readonly email: string;
  readonly password: string;
}

export interface CustomerRegistrationRequest {
  readonly fullName: string;
  readonly email: string;
  readonly password: string;
}

export interface ProviderRegistrationRequest extends CustomerRegistrationRequest {
  readonly city: string;
  readonly state: string;
  readonly country: string;
  readonly bio?: string;
  readonly locality?: string;
  readonly postalCode?: string;
}

export interface AuthenticationResponse {
  readonly id: string;
  readonly fullName: string;
  readonly email: string;
  readonly roles: BackendRole[];
  readonly accessToken: string;
  readonly expiresAt: string;
}

@Injectable({ providedIn: 'root' })
export class AuthenticationApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  login(request: LoginRequest): Observable<AuthenticationResponse> {
    return this.http.post<AuthenticationResponse>(`${this.config.baseUrl}/auth/login`, request);
  }

  registerCustomer(request: CustomerRegistrationRequest): Observable<AuthenticationResponse> {
    return this.http.post<AuthenticationResponse>(
      `${this.config.baseUrl}/auth/register/customer`,
      request,
    );
  }

  registerProvider(request: ProviderRegistrationRequest): Observable<AuthenticationResponse> {
    return this.http.post<AuthenticationResponse>(
      `${this.config.baseUrl}/auth/register/provider`,
      request,
    );
  }
}
