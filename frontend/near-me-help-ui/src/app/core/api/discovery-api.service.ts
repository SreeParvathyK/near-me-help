// <copyright file="discovery-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';

export interface ServiceCatalogItem {
  readonly id: string;
  readonly name: string;
  readonly description: string | null;
}

export interface ServiceCatalogCategory extends ServiceCatalogItem {
  readonly services: ServiceCatalogItem[];
}

export interface ProviderLocation {
  readonly locality: string | null;
  readonly city: string;
  readonly state: string;
  readonly country: string;
  readonly postalCode: string | null;
}

export interface ProviderDiscoveryService {
  readonly serviceId: string;
  readonly name: string;
  readonly categoryId: string;
  readonly categoryName: string;
  readonly experienceYears: number;
  readonly startingPrice: number | null;
}

export interface ProviderDiscoveryAvailability {
  readonly dayOfWeek: string;
  readonly startTime: string;
  readonly endTime: string;
}

export interface ProviderDiscoveryItem {
  readonly providerId: string;
  readonly fullName: string;
  readonly bio: string | null;
  readonly location: ProviderLocation | null;
  readonly services: ProviderDiscoveryService[];
  readonly serviceAreas: ProviderLocation[];
}

export interface ProviderDiscoveryDetail extends ProviderDiscoveryItem {
  readonly availability: ProviderDiscoveryAvailability[];
}

export interface ProviderDiscoveryPage {
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly items: ProviderDiscoveryItem[];
}

export interface ProviderReview {
  readonly id: string;
  readonly bookingId: string;
  readonly rating: number | null;
  readonly comment: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

export interface ProviderReviewPage {
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly items: ProviderReview[];
}

export interface ProviderSearchRequest {
  readonly serviceId?: string;
  readonly categoryId?: string;
  readonly city?: string;
  readonly state?: string;
  readonly country?: string;
  readonly postalCode?: string;
  readonly dayOfWeek?: string;
  readonly page?: number;
  readonly pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class DiscoveryApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  getServiceCatalog(): Observable<ServiceCatalogCategory[]> {
    return this.http.get<ServiceCatalogCategory[]>(`${this.config.baseUrl}/services`);
  }

  searchProviders(search: ProviderSearchRequest): Observable<ProviderDiscoveryPage> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(search)) {
      if (value !== undefined && value !== null && value !== '') {
        params = params.set(key, value);
      }
    }

    return this.http.get<ProviderDiscoveryPage>(`${this.config.baseUrl}/providers`, { params });
  }

  getProvider(providerId: string): Observable<ProviderDiscoveryDetail> {
    return this.http.get<ProviderDiscoveryDetail>(
      `${this.config.baseUrl}/providers/${providerId}`,
    );
  }

  getProviderReviews(
    providerId: string,
    page = 1,
    pageSize = 20,
  ): Observable<ProviderReviewPage> {
    const params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    return this.http.get<ProviderReviewPage>(
      `${this.config.baseUrl}/providers/${providerId}/reviews`,
      { params },
    );
  }
}
