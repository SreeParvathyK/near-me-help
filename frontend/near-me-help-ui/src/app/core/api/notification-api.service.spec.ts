// <copyright file="notification-api.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_CONFIG } from './api-config';
import { NotificationApiService } from './notification-api.service';

describe('NotificationApiService', () => {
  let service: NotificationApiService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
      ],
    });
    service = TestBed.inject(NotificationApiService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('loads notifications and the global unread count separately', () => {
    service.getNotifications('admin').subscribe();
    service.getUnreadCount('admin').subscribe();

    const list = httpTesting.expectOne(
      (request) => request.url === '/api/notifications/me' &&
      request.params.get('workspace') === 'admin' &&
        request.params.get('page') === '1' &&
        request.params.get('pageSize') === '20',
    );
    expect(list.request.method).toBe('GET');
    list.flush({ page: 1, pageSize: 20, totalCount: 0, items: [] });

    const count = httpTesting.expectOne(
      (request) => request.url === '/api/notifications/me/unread-count' &&
        request.params.get('workspace') === 'admin',
    );
    expect(count.request.method).toBe('GET');
    count.flush({ unreadCount: 27 });
  });

  it('marks one or all notifications as read', () => {
    service.markAsRead('notification-one').subscribe();
    service.markAllAsRead('admin').subscribe();

    const one = httpTesting.expectOne('/api/notifications/notification-one/read');
    expect(one.request.method).toBe('PUT');
    expect(one.request.body).toBeNull();
    one.flush({
      id: 'notification-one',
      type: 'ProviderVerificationRequested',
      title: 'New provider registration',
      message: 'A provider is awaiting review.',
      relatedEntityType: 'ProviderProfile',
      relatedEntityId: 'provider-one',
      isRead: true,
      createdAt: '2026-12-08T00:00:00Z',
      readAt: '2026-12-08T01:00:00Z',
    });

    const all = httpTesting.expectOne(
      (request) => request.url === '/api/notifications/me/read-all' &&
        request.params.get('workspace') === 'admin',
    );
    expect(all.request.method).toBe('PUT');
    all.flush({ updatedCount: 2 });
  });
});
