// <copyright file="authentication.interceptor.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthSessionService } from '../auth/auth-session.service';
import { API_CONFIG } from '../api/api-config';
import { isApiHttpError } from './api-http-error';
import { authenticationInterceptor } from './authentication.interceptor';
import { httpErrorInterceptor } from './http-error.interceptor';

describe('authenticationInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let session: AuthSessionService;
  let router: Router;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([
          httpErrorInterceptor,
          authenticationInterceptor,
        ])),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });

    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
    session = TestBed.inject(AuthSessionService);
    router = TestBed.inject(Router);
    session.start({
      id: '00000000-0000-0000-0000-000000000001',
      fullName: 'Test User',
      email: 'test@example.com',
      roles: ['Customer'],
      accessToken: 'token',
      expiresAt: '2030-01-01T00:00:00Z',
    });
  });

  afterEach(() => {
    httpTesting.verify();
    sessionStorage.clear();
  });

  it('adds the bearer token only to configured API requests', () => {
    http.get('/api/services').subscribe();
    const apiRequest = httpTesting.expectOne('/api/services');
    expect(apiRequest.request.headers.get('Authorization')).toBe('Bearer token');
    apiRequest.flush([]);

    http.get('https://example.com/external').subscribe();
    const externalRequest = httpTesting.expectOne('https://example.com/external');
    expect(externalRequest.request.headers.has('Authorization')).toBe(false);
    externalRequest.flush({});
  });

  it('clears the session and redirects on a 401 while preserving wrapped error details', () => {
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const backendError = { title: 'Token invalid' };

    http.get('/api/bookings/me').subscribe({
      error: (error: unknown) => {
        expect(isApiHttpError(error)).toBe(true);
        if (isApiHttpError(error)) {
          expect(error.status).toBe(401);
          expect(error.backendError).toEqual(backendError);
        }
      },
    });

    httpTesting.expectOne('/api/bookings/me').flush(backendError, {
      status: 401,
      statusText: 'Unauthorized',
    });

    expect(session.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login'], {
      queryParams: { returnUrl: '/' },
    });
  });

  it('does not clear a valid session on 403', () => {
    http.get('/api/admin/provider-verifications').subscribe({
      error: () => undefined,
    });

    httpTesting.expectOne('/api/admin/provider-verifications').flush({}, {
      status: 403,
      statusText: 'Forbidden',
    });

    expect(session.isAuthenticated()).toBe(true);
  });
});
