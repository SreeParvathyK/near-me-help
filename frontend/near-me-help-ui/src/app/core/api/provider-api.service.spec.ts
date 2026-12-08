// <copyright file="provider-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { ProviderApiService } from './provider-api.service';

describe('ProviderApiService', () => {
  let service: ProviderApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    service = TestBed.inject(ProviderApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('loads and replaces the provider profile', () => {
    service.getProfile().subscribe();
    const profileResponse = {
      fullName: 'Provider',
      email: 'provider@example.com',
      bio: null,
      locality: null,
      city: 'Bengaluru',
      state: 'Karnataka',
      country: 'India',
      postalCode: null,
      verificationStatus: 'Pending',
    } as const;
    service.updateProfile({
      bio: null,
      locality: null,
      city: 'Bengaluru',
      state: 'Karnataka',
      country: 'India',
      postalCode: null,
    }).subscribe();

    const requests = httpTesting.match('/api/providers/me');
    expect(requests.map((request) => request.request.method)).toEqual(['GET', 'PUT']);
    requests[0]!.flush(profileResponse);
    requests[1]!.flush(profileResponse);
  });

  it('uses bare arrays for services, areas and availability replacements', () => {
    service.replaceServices([]).subscribe();
    service.replaceServiceAreas([]).subscribe();
    service.replaceAvailability([]).subscribe();

    const serviceRequest = httpTesting.expectOne('/api/providers/me/services');
    const areaRequest = httpTesting.expectOne('/api/providers/me/service-areas');
    const availabilityRequest = httpTesting.expectOne('/api/providers/me/availability');
    expect(serviceRequest.request.method).toBe('PUT');
    expect(areaRequest.request.method).toBe('PUT');
    expect(availabilityRequest.request.method).toBe('PUT');
    expect(serviceRequest.request.body).toEqual([]);
    expect(areaRequest.request.body).toEqual([]);
    expect(availabilityRequest.request.body).toEqual([]);
    serviceRequest.flush([]);
    areaRequest.flush([]);
    availabilityRequest.flush([]);
  });
});
