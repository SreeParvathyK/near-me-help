// <copyright file="default-header.component.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { ChangeDetectorRef, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { catchError, filter, forkJoin, of, timer } from 'rxjs';
import { FormsModule } from '@angular/forms';
import {
  ContainerComponent,
  HeaderComponent,
  HeaderTogglerDirective,
  SidebarToggleDirective,
} from '@coreui/angular';
import { AuthSessionService } from './core/auth/auth-session.service';
import { AppRole, isAppRole, ROLE_LABELS } from './workspace-navigation';
import {
  NotificationApiService,
  NotificationItem,
} from './core/api/notification-api.service';

@Component({
  selector: 'app-default-header',
  styleUrl: './default-header.component.css',
  templateUrl: './default-header.component.html',
  imports: [
    ContainerComponent,
    FormsModule,
    HeaderComponent,
    HeaderTogglerDirective,
    RouterLink,
    SidebarToggleDirective,
  ],
})
export class DefaultHeaderComponent {
  private readonly router = inject(Router);
  private readonly auth = inject(AuthSessionService);
  private readonly notificationsApi = inject(NotificationApiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);
  private notificationRefreshGeneration = 0;
  readonly sidebarId = 'app-sidebar';
  activeRole: AppRole = 'customer';
  notificationMenuOpen = false;
  notificationLoading = false;
  notificationUpdating = false;
  notificationError = '';
  notifications: NotificationItem[] = [];
  unreadCount = 0;

  readonly roleLabels = ROLE_LABELS;

  constructor() {
    this.updateActiveRole();
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        this.updateActiveRole();
        if (this.auth.isAuthenticated()) {
          this.refreshNotifications();
        }
      });

    timer(0, 30_000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.auth.isAuthenticated()) {
          this.refreshNotifications();
        }
      });
  }

  get profileInitials(): string {
    return this.auth.session()?.fullName
      .split(' ')
      .filter(Boolean)
      .map((part) => part[0]?.toUpperCase() ?? '')
      .slice(0, 2)
      .join('') ?? '';
  }

  get fullName(): string {
    return this.auth.session()?.fullName ?? '';
  }

  get availableRoles(): AppRole[] {
    return this.auth.workspaceRoles();
  }

  get showProfileLink(): boolean {
    return this.activeRole !== 'admin';
  }

  switchRole(selectedRole: string): void {
    if (isAppRole(selectedRole) && this.auth.hasRole(selectedRole)) {
      void this.router.navigateByUrl(`/${selectedRole}/dashboard`);
    }
  }

  signOut(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/');
  }

  toggleNotifications(): void {
    this.notificationMenuOpen = !this.notificationMenuOpen;
    if (this.notificationMenuOpen) {
      this.refreshNotifications();
    }
  }

  openNotification(notification: NotificationItem): void {
    if (notification.isRead) {
      this.navigateFromNotification(notification);
      return;
    }

    this.notificationRefreshGeneration++;
    this.notificationLoading = false;
    this.notificationUpdating = true;
    this.notificationsApi.markAsRead(notification.id)
      .pipe(
        catchError(() => {
          this.notificationError = 'This notification could not be marked as read.';
          this.changeDetector.markForCheck();
          return of(null);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((updated) => {
        this.notificationUpdating = false;
        if (updated) {
          this.unreadCount = Math.max(0, this.unreadCount - 1);
          this.notifications = this.notifications.map((item) =>
            item.id === updated.id ? updated : item,
          );
        }
        this.changeDetector.markForCheck();
        if (updated) {
          this.navigateFromNotification(updated);
        }
      });
  }

  markAllNotificationsRead(): void {
    this.notificationRefreshGeneration++;
    this.notificationLoading = false;
    this.notificationUpdating = true;
    this.notificationError = '';
    this.notificationsApi.markAllAsRead(this.activeRole)
      .pipe(
        catchError(() => {
          this.notificationError = 'Notifications could not be marked as read.';
          this.changeDetector.markForCheck();
          return of(null);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.notificationUpdating = false;
        if (result) {
          this.notifications = this.notifications.map((item) =>
            item.isRead ? item : { ...item, isRead: true, readAt: new Date().toISOString() },
          );
          this.unreadCount = 0;
        }
        this.changeDetector.markForCheck();
      });
  }

  formatNotificationDate(value: string): string {
    return new Intl.DateTimeFormat(undefined, {
      dateStyle: 'medium',
      timeStyle: 'short',
    }).format(new Date(value));
  }

  private refreshNotifications(): void {
    const generation = ++this.notificationRefreshGeneration;
    this.notificationLoading = true;
    this.notificationError = '';
    this.changeDetector.markForCheck();
    forkJoin({
      page: this.notificationsApi.getNotifications(this.activeRole),
      count: this.notificationsApi.getUnreadCount(this.activeRole),
    })
      .pipe(
        catchError(() => {
          if (generation === this.notificationRefreshGeneration) {
            this.notificationError = 'Notifications could not be loaded.';
            this.changeDetector.markForCheck();
          }
          return of(null);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (generation !== this.notificationRefreshGeneration) {
          return;
        }
        this.notificationLoading = false;
        if (result) {
          this.notifications = result.page.items;
          this.unreadCount = result.count.unreadCount;
        }
        this.changeDetector.markForCheck();
      });
  }

  private navigateFromNotification(notification: NotificationItem): void {
    this.notificationMenuOpen = false;
    if (
      this.auth.hasRole('admin') &&
      (notification.type === 'ProviderVerificationRequested' ||
        notification.type === 'ProviderVerificationResubmitted')
    ) {
      void this.router.navigateByUrl('/admin/verification');
    }
  }

  private updateActiveRole(): void {
    const role = this.router.url.split('/')[1] ?? '';
    if (isAppRole(role)) {
      this.activeRole = role;
    }
  }
}
