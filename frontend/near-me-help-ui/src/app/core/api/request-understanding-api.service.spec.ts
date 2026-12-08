// <copyright file="request-understanding-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { RequestUnderstandingApiService } from './request-understanding-api.service';

describe('RequestUnderstandingApiService', () => {
  let service: RequestUnderstandingApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    service = TestBed.inject(RequestUnderstandingApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('posts the natural-language request to the ASP.NET AI endpoint', () => {
    service.understand('Leaking kitchen tap').subscribe();
    const request = httpTesting.expectOne('/api/ai/request-understanding');

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ request: 'Leaking kitchen tap' });
    request.flush({
      matched: true,
      categoryId: 'category-id',
      serviceId: 'service-id',
      categoryName: 'Home Maintenance',
      serviceName: 'Kitchen Faucet Repair',
      problem: 'Leaking tap',
      urgency: 'High',
    });
  });
});
