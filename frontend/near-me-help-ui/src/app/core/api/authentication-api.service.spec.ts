// <copyright file="authentication-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { AuthenticationApiService } from './authentication-api.service';

describe('AuthenticationApiService', () => {
  let service: AuthenticationApiService;
  let httpTesting: HttpTestingController;

  const response = {
    id: '00000000-0000-0000-0000-000000000001',
    fullName: 'Test User',
    email: 'test@example.com',
    roles: ['Customer'],
    accessToken: 'token',
    expiresAt: '2030-01-01T00:00:00Z',
  } as const;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });

    service = TestBed.inject(AuthenticationApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('posts the login contract without a frontend role', () => {
    const requestBody = { email: 'test@example.com', password: 'password' };
    service.login(requestBody).subscribe();

    const request = httpTesting.expectOne('/api/auth/login');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(requestBody);
    request.flush(response);
  });

  it('posts only the customer registration fields', () => {
    const requestBody = {
      fullName: 'Test User',
      email: 'test@example.com',
      password: 'password',
    };
    service.registerCustomer(requestBody).subscribe();

    const request = httpTesting.expectOne('/api/auth/register/customer');
    expect(request.request.body).toEqual(requestBody);
    request.flush(response);
  });

  it('posts the provider registration contract with optional profile fields', () => {
    const requestBody = {
      fullName: 'Test Provider',
      email: 'provider@example.com',
      password: 'password',
      city: 'Bengaluru',
      state: 'Karnataka',
      country: 'India',
      bio: 'Local repair professional',
      locality: 'Koramangala',
      postalCode: '560034',
    };
    service.registerProvider(requestBody).subscribe();

    const request = httpTesting.expectOne('/api/auth/register/provider');
    expect(request.request.body).toEqual(requestBody);
    expect(request.request.body).not.toHaveProperty('phone');
    expect(request.request.body).not.toHaveProperty('serviceCategory');
    expect(request.request.body).not.toHaveProperty('role');
    request.flush({ ...response, roles: ['Provider'] });
  });
});
