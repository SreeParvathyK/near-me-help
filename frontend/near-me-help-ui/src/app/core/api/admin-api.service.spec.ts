// <copyright file="admin-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdminApiService } from './admin-api.service';
import { API_CONFIG } from './api-config';

describe('AdminApiService', () => {
  let service: AdminApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    service = TestBed.inject(AdminApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('lists and updates provider verifications', () => {
    const providerId = '00000000-0000-0000-0000-000000000001';
    service.getProviderVerifications('Pending').subscribe();
    service.updateProviderVerification(providerId, 'MoreInformationRequired', 'More detail').subscribe();

    const listRequest = httpTesting.expectOne(
      '/api/admin/provider-verifications?status=Pending',
    );
    listRequest.flush([]);
    const updateRequest = httpTesting.expectOne(
      `/api/admin/provider-verifications/${providerId}`,
    );
    expect(updateRequest.request.body).toEqual({
      status: 'MoreInformationRequired',
      remarks: 'More detail',
    });
    updateRequest.flush({});
  });
});
