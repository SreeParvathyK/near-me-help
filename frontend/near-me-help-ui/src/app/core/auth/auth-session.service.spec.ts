// <copyright file="auth-session.service.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { AuthenticationResponse } from '../api/authentication-api.service';
import { AuthSessionService } from './auth-session.service';

describe('AuthSessionService', () => {
  const session: AuthenticationResponse = {
    id: '00000000-0000-0000-0000-000000000001',
    fullName: 'Test User',
    email: 'test@example.com',
    roles: ['Customer', 'Provider'],
    accessToken: 'token',
    expiresAt: '2030-01-01T00:00:00Z',
  };

  beforeEach(() => sessionStorage.clear());
  afterEach(() => sessionStorage.clear());

  it('persists and restores a valid session', () => {
    const service = new AuthSessionService();
    service.start(session);

    const restored = new AuthSessionService();
    expect(restored.getSession()).toEqual(session);
    expect(restored.workspaceRoles()).toEqual(['customer', 'provider']);
  });

  it.each([
    ['missing id', { ...session, id: undefined }],
    ['empty id', { ...session, id: '   ' }],
    ['empty full name', { ...session, fullName: '' }],
    ['empty email', { ...session, email: '  ' }],
    ['empty access token', { ...session, accessToken: '' }],
    ['empty roles', { ...session, roles: [] }],
    ['invalid role', { ...session, roles: ['Customer', 'Manager'] }],
    ['invalid expiry', { ...session, expiresAt: 'not-a-date' }],
  ])('rejects a malformed response with %s', (_description, response) => {
    const service = new AuthSessionService();
    service.start(session);

    service.start(response as unknown as AuthenticationResponse);

    expect(service.getSession()).toBeNull();
    expect(service.isAuthenticated()).toBe(false);
    expect(sessionStorage.length).toBe(0);
  });

  it('accepts valid multi-role responses', () => {
    const service = new AuthSessionService();

    service.start({ ...session, roles: ['Customer', 'Provider', 'Admin'] });

    expect(service.isAuthenticated()).toBe(true);
    expect(service.workspaceRoles()).toEqual(['customer', 'provider', 'admin']);
  });

  it('clears an expired session instead of authenticating it', () => {
    const service = new AuthSessionService();
    service.start({ ...session, expiresAt: '2020-01-01T00:00:00Z' });

    expect(service.isAuthenticated()).toBe(false);
    expect(sessionStorage.length).toBe(0);
  });

  it('clears persisted data during logout', () => {
    const service = new AuthSessionService();
    service.start(session);
    service.logout();

    expect(service.getSession()).toBeNull();
    expect(sessionStorage.length).toBe(0);
  });
});
