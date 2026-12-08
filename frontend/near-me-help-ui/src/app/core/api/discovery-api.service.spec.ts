// <copyright file="discovery-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { DiscoveryApiService } from './discovery-api.service';

describe('DiscoveryApiService', () => {
  let service: DiscoveryApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    service = TestBed.inject(DiscoveryApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('loads the public service catalogue', () => {
    service.getServiceCatalog().subscribe();
    const request = httpTesting.expectOne('/api/services');
    expect(request.request.method).toBe('GET');
    request.flush([]);
  });

  it('sends provider search using backend GUID filters and pagination', () => {
    service.searchProviders({
      categoryId: '00000000-0000-0000-0000-000000000001',
      city: 'Bengaluru',
      page: 2,
      pageSize: 20,
    }).subscribe();

    const request = httpTesting.expectOne((candidate) =>
      candidate.url === '/api/providers');
    expect(request.request.params.get('categoryId')).toBe('00000000-0000-0000-0000-000000000001');
    expect(request.request.params.get('city')).toBe('Bengaluru');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('20');
    request.flush({ page: 2, pageSize: 20, totalCount: 0, items: [] });
  });

  it('uses serviceId as the effective backend filter when a service is selected', () => {
    service.searchProviders({
      serviceId: '00000000-0000-0000-0000-000000000002',
    }).subscribe();

    const request = httpTesting.expectOne((candidate) =>
      candidate.url === '/api/providers');
    expect(request.request.params.get('serviceId')).toBe(
      '00000000-0000-0000-0000-000000000002',
    );
    expect(request.request.params.has('categoryId')).toBe(false);
    request.flush({ page: 1, pageSize: 20, totalCount: 0, items: [] });
  });

  it('loads provider detail and reviews with GUID routes', () => {
    const providerId = '00000000-0000-0000-0000-000000000001';
    service.getProvider(providerId).subscribe();
    service.getProviderReviews(providerId, 1, 20).subscribe();

    httpTesting.expectOne(`/api/providers/${providerId}`).flush({
      providerId,
      fullName: 'Provider',
      bio: null,
      location: null,
      services: [],
      serviceAreas: [],
      availability: [],
    });
    const reviewRequest = httpTesting.expectOne(
      `/api/providers/${providerId}/reviews?page=1&pageSize=20`,
    );
    reviewRequest.flush({ page: 1, pageSize: 20, totalCount: 0, items: [] });
  });
});
