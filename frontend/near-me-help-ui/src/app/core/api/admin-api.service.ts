// <copyright file="admin-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';

export type VerificationStatus =
  | 'Pending'
  | 'Approved'
  | 'Rejected'
  | 'MoreInformationRequired';

export interface ProviderVerification {
  readonly providerId: string;
  readonly fullName: string;
  readonly email: string;
  readonly verificationStatus: VerificationStatus;
  readonly verificationRemarks: string | null;
  readonly reviewedBy: string | null;
  readonly reviewedAt: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

@Injectable({ providedIn: 'root' })
export class AdminApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  getProviderVerifications(status: VerificationStatus = 'Pending'):
    Observable<ProviderVerification[]> {
    const params = new HttpParams().set('status', status);
    return this.http.get<ProviderVerification[]>(
      `${this.config.baseUrl}/admin/provider-verifications`,
      { params },
    );
  }

  updateProviderVerification(
    providerId: string,
    status: 'Approved' | 'Rejected' | 'MoreInformationRequired',
    remarks: string | null,
  ): Observable<ProviderVerification> {
    return this.http.put<ProviderVerification>(
      `${this.config.baseUrl}/admin/provider-verifications/${providerId}`,
      { status, remarks },
    );
  }
}
