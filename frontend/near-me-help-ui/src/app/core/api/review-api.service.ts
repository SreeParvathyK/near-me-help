// <copyright file="review-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';

export interface ReviewSubmission {
  readonly rating: number | null;
  readonly comment: string | null;
}

export interface ReviewResponse {
  readonly id: string;
  readonly bookingId: string;
  readonly rating: number | null;
  readonly comment: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

@Injectable({ providedIn: 'root' })
export class ReviewApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  submit(bookingId: string, review: ReviewSubmission): Observable<ReviewResponse> {
    return this.http.post<ReviewResponse>(
      `${this.config.baseUrl}/bookings/${bookingId}/review`,
      review,
    );
  }
}
