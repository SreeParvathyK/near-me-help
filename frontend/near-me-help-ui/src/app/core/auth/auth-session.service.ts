// <copyright file="auth-session.service.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { Injectable, signal } from '@angular/core';
import { appRoleFor, AppRole, backendRoleFor, isBackendRole } from '../../workspace-navigation';
import { AuthenticationResponse } from '../api/authentication-api.service';

const SESSION_STORAGE_KEY = 'near-me-help.auth-session';

@Injectable({ providedIn: 'root' })
export class AuthSessionService {
  private readonly sessionState = signal<AuthenticationResponse | null>(this.restore());

  readonly session = this.sessionState.asReadonly();

  getSession(): AuthenticationResponse | null {
    const session = this.sessionState();
    if (session && !this.isUnexpired(session)) {
      this.logout();
      return null;
    }

    return session;
  }

  isAuthenticated(): boolean {
    return this.getSession() !== null;
  }

  hasRole(role: AppRole): boolean {
    return this.getSession()?.roles.includes(backendRoleFor(role)) ?? false;
  }

  workspaceRoles(): AppRole[] {
    const roles = this.getSession()?.roles ?? [];
    return roles
      .map((role) => appRoleFor(role))
      .filter((role): role is AppRole => role !== null);
  }

  accessToken(): string | null {
    return this.getSession()?.accessToken ?? null;
  }

  start(response: AuthenticationResponse): void {
    if (!this.isAuthenticationResponse(response) || !this.isUnexpired(response)) {
      this.logout();
      return;
    }

    this.write(response);
    this.sessionState.set(response);
  }

  logout(): void {
    this.sessionState.set(null);
    if (typeof sessionStorage !== 'undefined') {
      sessionStorage.removeItem(SESSION_STORAGE_KEY);
    }
  }

  private restore(): AuthenticationResponse | null {
    if (typeof sessionStorage === 'undefined') {
      return null;
    }

    const stored = sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!stored) {
      return null;
    }

    try {
      const value: unknown = JSON.parse(stored);
      if (this.isAuthenticationResponse(value) && this.isUnexpired(value)) {
        return value;
      }
    } catch {
      // Invalid persisted data is discarded below.
    }

    sessionStorage.removeItem(SESSION_STORAGE_KEY);
    return null;
  }

  private write(response: AuthenticationResponse): void {
    if (typeof sessionStorage !== 'undefined') {
      sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(response));
    }
  }

  private isAuthenticationResponse(value: unknown): value is AuthenticationResponse {
    if (!value || typeof value !== 'object') {
      return false;
    }

    const candidate = value as Record<string, unknown>;
    return (
      this.isNonEmptyString(candidate['id']) &&
      this.isNonEmptyString(candidate['fullName']) &&
      this.isNonEmptyString(candidate['email']) &&
      this.isNonEmptyString(candidate['accessToken']) &&
      this.isNonEmptyString(candidate['expiresAt']) &&
      Array.isArray(candidate['roles']) &&
      candidate['roles'].length > 0 &&
      candidate['roles'].every((role) => typeof role === 'string' && isBackendRole(role))
    );
  }

  private isNonEmptyString(value: unknown): value is string {
    return typeof value === 'string' && value.trim().length > 0;
  }

  private isUnexpired(response: AuthenticationResponse): boolean {
    const expiresAt = Date.parse(response.expiresAt);
    return Number.isFinite(expiresAt) && expiresAt > Date.now();
  }
}
