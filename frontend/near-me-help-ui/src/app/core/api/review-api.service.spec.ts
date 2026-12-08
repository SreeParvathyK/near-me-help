// <copyright file="review-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { ReviewApiService } from './review-api.service';

describe('ReviewApiService', () => {
  it('posts a review to the completed booking route', () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    const httpTesting = TestBed.inject(HttpTestingController);
    const service = TestBed.inject(ReviewApiService);
    const bookingId = '00000000-0000-0000-0000-000000000001';

    service.submit(bookingId, { rating: 5, comment: 'Good service' }).subscribe();

    const request = httpTesting.expectOne(`/api/bookings/${bookingId}/review`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ rating: 5, comment: 'Good service' });
    request.flush({});
    httpTesting.verify();
  });
});
