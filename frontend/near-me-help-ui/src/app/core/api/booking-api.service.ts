// <copyright file="booking-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';

export type ServiceRequestUrgency = 'Low' | 'Medium' | 'High' | 'Emergency';
export type ServiceRequestStatus = 'Open' | 'Completed' | 'Cancelled';
export type BookingStatus = 'Pending' | 'Accepted' | 'Rejected' | 'Cancelled' | 'Completed';
export type CancellationActor = 'Customer' | 'Provider' | 'Admin';

export interface CreateServiceRequest {
  readonly originalDescription: string;
  readonly categoryId: string | null;
  readonly serviceId: string | null;
  readonly problemDescription: string | null;
  readonly urgency: ServiceRequestUrgency | null;
  readonly preferredDate: string;
  readonly preferredStartTime: string;
  readonly preferredEndTime: string;
  readonly timeZoneId: string;
  readonly locality: string | null;
  readonly city: string;
  readonly state: string;
  readonly country: string;
  readonly postalCode: string | null;
  readonly latitude: number | null;
  readonly longitude: number | null;
}

export interface ServiceRequestResponse extends CreateServiceRequest {
  readonly id: string;
  readonly categoryName: string | null;
  readonly serviceName: string | null;
  readonly status: ServiceRequestStatus;
  readonly createdAt: string;
  readonly updatedAt: string;
}

export interface BookingServiceRequestSummary {
  readonly id: string;
  readonly originalDescription: string;
  readonly categoryId: string | null;
  readonly categoryName: string | null;
  readonly serviceId: string | null;
  readonly serviceName: string | null;
  readonly status: ServiceRequestStatus;
  readonly preferredDate: string;
  readonly preferredStartTime: string;
  readonly preferredEndTime: string;
  readonly timeZoneId: string;
  readonly locality: string | null;
  readonly city: string;
  readonly state: string;
  readonly country: string;
  readonly postalCode: string | null;
}

export interface BookingResponse {
  readonly id: string;
  readonly serviceRequestId: string;
  readonly providerId: string;
  readonly status: BookingStatus;
  readonly providerResponseAt: string | null;
  readonly cancellationActor: CancellationActor | null;
  readonly cancellationReason: string | null;
  readonly cancelledAt: string | null;
  readonly completedAt: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
  readonly hasReview: boolean;
  readonly serviceRequest: BookingServiceRequestSummary;
}

@Injectable({ providedIn: 'root' })
export class BookingApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  createServiceRequest(request: CreateServiceRequest): Observable<ServiceRequestResponse> {
    return this.http.post<ServiceRequestResponse>(
      `${this.config.baseUrl}/service-requests`,
      request,
    );
  }

  createBooking(serviceRequestId: string, providerId: string): Observable<BookingResponse> {
    return this.http.post<BookingResponse>(
      `${this.config.baseUrl}/service-requests/${serviceRequestId}/bookings`,
      { providerId },
    );
  }

  getCustomerBookings(): Observable<BookingResponse[]> {
    return this.http.get<BookingResponse[]>(`${this.config.baseUrl}/bookings/me`);
  }

  getProviderBookings(): Observable<BookingResponse[]> {
    return this.http.get<BookingResponse[]>(`${this.config.baseUrl}/providers/me/bookings`);
  }

  acceptProviderBooking(bookingId: string): Observable<BookingResponse> {
    return this.http.put<BookingResponse>(
      `${this.config.baseUrl}/providers/me/bookings/${bookingId}/accept`,
      null,
    );
  }

  rejectProviderBooking(bookingId: string): Observable<BookingResponse> {
    return this.http.put<BookingResponse>(
      `${this.config.baseUrl}/providers/me/bookings/${bookingId}/reject`,
      null,
    );
  }

  completeProviderBooking(bookingId: string): Observable<BookingResponse> {
    return this.http.put<BookingResponse>(
      `${this.config.baseUrl}/providers/me/bookings/${bookingId}/complete`,
      null,
    );
  }
}
