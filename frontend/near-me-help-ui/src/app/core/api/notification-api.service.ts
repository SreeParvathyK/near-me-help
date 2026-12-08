// <copyright file="notification-api.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_CONFIG } from './api-config';
import { AppRole } from '../../workspace-navigation';

export interface NotificationItem {
  readonly id: string;
  readonly type: string;
  readonly title: string;
  readonly message: string;
  readonly relatedEntityType: string | null;
  readonly relatedEntityId: string | null;
  readonly isRead: boolean;
  readonly createdAt: string;
  readonly readAt: string | null;
}

export interface NotificationPage {
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly items: NotificationItem[];
}

export interface UnreadNotificationCount {
  readonly unreadCount: number;
}

export interface MarkAllNotificationsRead {
  readonly updatedCount: number;
}

@Injectable({ providedIn: 'root' })
export class NotificationApiService {
  private readonly http = inject(HttpClient);
  private readonly config = inject(API_CONFIG);

  getNotifications(
    workspace: AppRole,
    page = 1,
    pageSize = 20,
  ): Observable<NotificationPage> {
    const params = new HttpParams()
      .set('workspace', workspace)
      .set('page', page)
      .set('pageSize', pageSize);
    return this.http.get<NotificationPage>(
      `${this.config.baseUrl}/notifications/me`,
      { params },
    );
  }

  getUnreadCount(workspace: AppRole): Observable<UnreadNotificationCount> {
    const params = new HttpParams().set('workspace', workspace);
    return this.http.get<UnreadNotificationCount>(
      `${this.config.baseUrl}/notifications/me/unread-count`,
      { params },
    );
  }

  markAsRead(notificationId: string): Observable<NotificationItem> {
    return this.http.put<NotificationItem>(
      `${this.config.baseUrl}/notifications/${notificationId}/read`,
      null,
    );
  }

  markAllAsRead(workspace: AppRole): Observable<MarkAllNotificationsRead> {
    const params = new HttpParams().set('workspace', workspace);
    return this.http.put<MarkAllNotificationsRead>(
      `${this.config.baseUrl}/notifications/me/read-all`,
      null,
      { params },
    );
  }
}
