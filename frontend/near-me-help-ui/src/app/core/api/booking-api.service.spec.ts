// <copyright file="booking-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { BookingApiService, CreateServiceRequest } from './booking-api.service';

describe('BookingApiService', () => {
  let service: BookingApiService;
  let httpTesting: HttpTestingController;

  const request: CreateServiceRequest = {
    originalDescription: 'Repair a leaking tap',
    categoryId: '00000000-0000-0000-0000-000000000001',
    serviceId: '00000000-0000-0000-0000-000000000002',
    problemDescription: null,
    urgency: 'Medium',
    preferredDate: '2030-01-10',
    preferredStartTime: '10:00:00',
    preferredEndTime: '11:00:00',
    timeZoneId: 'Asia/Kolkata',
    locality: null,
    city: 'Bengaluru',
    state: 'Karnataka',
    country: 'India',
    postalCode: null,
    latitude: null,
    longitude: null,
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    service = TestBed.inject(BookingApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('posts the exact service request contract', () => {
    service.createServiceRequest(request).subscribe();

    const httpRequest = httpTesting.expectOne('/api/service-requests');
    expect(httpRequest.request.method).toBe('POST');
    expect(httpRequest.request.body).toEqual(request);
    httpRequest.flush({ ...request, id: 'request-id', status: 'Open' });
  });

  it('creates a booking from the service request and provider GUIDs', () => {
    const requestId = '00000000-0000-0000-0000-000000000003';
    const providerId = '00000000-0000-0000-0000-000000000004';
    service.createBooking(requestId, providerId).subscribe();

    const httpRequest = httpTesting.expectOne(`/api/service-requests/${requestId}/bookings`);
    expect(httpRequest.request.body).toEqual({ providerId });
    httpRequest.flush({ id: 'booking-id', status: 'Pending' });
  });

  it('loads customer and provider booking collections', () => {
    service.getCustomerBookings().subscribe();
    service.getProviderBookings().subscribe();

    httpTesting.expectOne('/api/bookings/me').flush([]);
    httpTesting.expectOne('/api/providers/me/bookings').flush([]);
  });

  it('uses provider booking status routes', () => {
    const bookingId = '00000000-0000-0000-0000-000000000005';
    service.acceptProviderBooking(bookingId).subscribe();
    service.rejectProviderBooking(bookingId).subscribe();
    service.completeProviderBooking(bookingId).subscribe();

    httpTesting.expectOne(`/api/providers/me/bookings/${bookingId}/accept`).flush({});
    httpTesting.expectOne(`/api/providers/me/bookings/${bookingId}/reject`).flush({});
    httpTesting.expectOne(`/api/providers/me/bookings/${bookingId}/complete`).flush({});
  });
});
