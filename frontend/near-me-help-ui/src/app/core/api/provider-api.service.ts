// <copyright file="provider-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';
import { ServiceCatalogCategory } from './discovery-api.service';

export type ProviderVerificationStatus =
  | 'Pending'
  | 'Approved'
  | 'Rejected'
  | 'MoreInformationRequired';

export interface ProviderProfile {
  readonly fullName: string;
  readonly email: string;
  readonly bio: string | null;
  readonly locality: string | null;
  readonly city: string | null;
  readonly state: string | null;
  readonly country: string | null;
  readonly postalCode: string | null;
  readonly verificationStatus: ProviderVerificationStatus;
}

export interface ProviderProfileUpdate {
  readonly bio: string | null;
  readonly locality: string | null;
  readonly city: string | null;
  readonly state: string | null;
  readonly country: string | null;
  readonly postalCode: string | null;
}

export interface ProviderServiceSelection {
  readonly serviceId: string;
  readonly experienceYears: number;
  readonly startingPrice: number | null;
}

export interface ProviderService extends ProviderServiceSelection {
  readonly serviceName: string;
  readonly categoryId: string;
  readonly categoryName: string;
  readonly isActive: boolean;
}

export interface ProviderServiceArea {
  readonly locality: string | null;
  readonly city: string;
  readonly state: string;
  readonly country: string;
  readonly postalCode: string | null;
}

export interface ProviderAvailability {
  readonly dayOfWeek: string;
  readonly startTime: string;
  readonly endTime: string;
}

@Injectable({ providedIn: 'root' })
export class ProviderApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  getProfile(): Observable<ProviderProfile> {
    return this.http.get<ProviderProfile>(`${this.config.baseUrl}/providers/me`);
  }

  updateProfile(profile: ProviderProfileUpdate): Observable<ProviderProfile> {
    return this.http.put<ProviderProfile>(`${this.config.baseUrl}/providers/me`, profile);
  }

  getCatalog(): Observable<ServiceCatalogCategory[]> {
    return this.http.get<ServiceCatalogCategory[]>(`${this.config.baseUrl}/services`);
  }

  getServices(): Observable<ProviderService[]> {
    return this.http.get<ProviderService[]>(`${this.config.baseUrl}/providers/me/services`);
  }

  replaceServices(selections: ProviderServiceSelection[]): Observable<ProviderService[]> {
    return this.http.put<ProviderService[]>(
      `${this.config.baseUrl}/providers/me/services`,
      selections,
    );
  }

  getServiceAreas(): Observable<ProviderServiceArea[]> {
    return this.http.get<ProviderServiceArea[]>(`${this.config.baseUrl}/providers/me/service-areas`);
  }

  replaceServiceAreas(areas: ProviderServiceArea[]): Observable<ProviderServiceArea[]> {
    return this.http.put<ProviderServiceArea[]>(
      `${this.config.baseUrl}/providers/me/service-areas`,
      areas,
    );
  }

  getAvailability(): Observable<ProviderAvailability[]> {
    return this.http.get<ProviderAvailability[]>(
      `${this.config.baseUrl}/providers/me/availability`,
    );
  }

  replaceAvailability(availability: ProviderAvailability[]): Observable<ProviderAvailability[]> {
    return this.http.put<ProviderAvailability[]>(
      `${this.config.baseUrl}/providers/me/availability`,
      availability,
    );
  }
}
