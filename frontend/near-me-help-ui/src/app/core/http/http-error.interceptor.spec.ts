// <copyright file="http-error.interceptor.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import {
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HttpClient } from '@angular/common/http';
import { isApiHttpError } from './api-http-error';
import { httpErrorInterceptor } from './http-error.interceptor';

describe('httpErrorInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([httpErrorInterceptor])),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('preserves backend validation details', () => {
    const backendError = { Email: ['Email is required.'] };

    http.get('/api/test').subscribe({
      error: (error: unknown) => {
        expect(isApiHttpError(error)).toBe(true);
        if (isApiHttpError(error)) {
          expect(error.status).toBe(400);
          expect(error.backendError).toEqual(backendError);
          expect(error.originalError.status).toBe(400);
        }
      },
    });

    httpTesting.expectOne('/api/test').flush(backendError, {
      status: 400,
      statusText: 'Bad Request',
    });
  });
});
