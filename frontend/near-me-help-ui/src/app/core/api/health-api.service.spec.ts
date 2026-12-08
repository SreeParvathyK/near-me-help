// <copyright file="health-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { HealthApiService } from './health-api.service';

describe('HealthApiService', () => {
  let service: HealthApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });

    service = TestBed.inject(HealthApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('uses the configured relative API base path for API health', () => {
    service.getApiHealth().subscribe((response) => {
      expect(response.status).toBe('running');
    });

    const request = httpTesting.expectOne('/api/health');
    expect(request.request.method).toBe('GET');
    request.flush({ status: 'running' });
  });

  it('uses the documented route for database health', () => {
    service.getDatabaseHealth().subscribe((response) => {
      expect(response.status).toBe('connected');
    });

    const request = httpTesting.expectOne('/api/health/database');
    expect(request.request.method).toBe('GET');
    request.flush({ status: 'connected' });
  });
});
