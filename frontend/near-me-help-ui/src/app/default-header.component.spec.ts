// <copyright file="default-header.component.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { DefaultHeaderComponent } from './default-header.component';
import { NotificationApiService, NotificationItem } from './core/api/notification-api.service';
import { AuthSessionService } from './core/auth/auth-session.service';

describe('DefaultHeaderComponent notifications', () => {
  let fixture: ComponentFixture<DefaultHeaderComponent>;
  let markAsRead: ReturnType<typeof vi.fn>;
  let markAllAsRead: ReturnType<typeof vi.fn>;
  let unreadCount: number;
  const notification: NotificationItem = {
    id: 'notification-one',
    type: 'ProviderVerificationRequested',
    title: 'New provider registration',
    message: 'A provider is awaiting review.',
    relatedEntityType: 'ProviderProfile',
    relatedEntityId: 'provider-one',
    isRead: false,
    createdAt: '2026-12-08T00:00:00Z',
    readAt: null,
  };

  beforeEach(async () => {
    sessionStorage.clear();
    unreadCount = 27;
    markAsRead = vi.fn(() => {
      unreadCount--;
      return of({ ...notification, isRead: true });
    });
    markAllAsRead = vi.fn(() => {
      unreadCount = 0;
      return of({ updatedCount: 1 });
    });
    await TestBed.configureTestingModule({
      imports: [DefaultHeaderComponent],
      providers: [
        provideRouter([]),
        {
          provide: NotificationApiService,
          useValue: {
            getNotifications: (workspace: string) => of({
              page: 1,
              pageSize: 20,
              totalCount: 1,
              items: [notification],
            }),
            getUnreadCount: (workspace: string) => of({ unreadCount }),
            markAsRead,
            markAllAsRead,
          },
        },
      ],
    }).compileComponents();

    TestBed.inject(AuthSessionService).start({
      id: 'admin-one',
      fullName: 'Test Admin',
      email: 'admin@example.com',
      roles: ['Admin'],
      accessToken: 'token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    fixture = TestBed.createComponent(DefaultHeaderComponent);
    fixture.componentInstance.activeRole = 'admin';
    fixture.detectChanges();
  });

  afterEach(() => sessionStorage.clear());

  it('shows the global unread count and newest notification list', async () => {
    fixture.componentInstance.toggleNotifications();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('27');

    expect(fixture.nativeElement.textContent).toContain('New provider registration');
    expect(fixture.nativeElement.textContent).toContain('A provider is awaiting review.');
    expect(fixture.nativeElement.textContent).toContain('Unread');
  });

  it('marks one provider verification notification read and navigates to review', async () => {
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture.componentInstance.toggleNotifications();
    fixture.detectChanges();
    fixture.componentInstance.openNotification(notification);
    await fixture.whenStable();

    expect(markAsRead).toHaveBeenCalledWith('notification-one');
    expect(navigate).toHaveBeenCalledWith('/admin/verification');
    expect(fixture.componentInstance.unreadCount).toBe(26);
  });

  it('marks all notifications as read', () => {
    fixture.componentInstance.toggleNotifications();
    fixture.componentInstance.markAllNotificationsRead();
    fixture.detectChanges();

    expect(markAllAsRead).toHaveBeenCalledOnce();
    expect(fixture.componentInstance.unreadCount).toBe(0);
    expect(fixture.componentInstance.notifications.every((item) => item.isRead)).toBe(true);
  });
});
