// <copyright file="auth-page.component.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { AuthPageComponent } from './auth-page.component';
import {
  AuthenticationApiService,
  AuthenticationResponse,
} from './core/api/authentication-api.service';
import { AuthSessionService } from './core/auth/auth-session.service';

describe('AuthPageComponent', () => {
  let fixture: ComponentFixture<AuthPageComponent>;
  let loginResponse: Subject<AuthenticationResponse>;
  let registrationResponse: Subject<AuthenticationResponse>;
  let routeData: { authMode: string };

  beforeEach(async () => {
    sessionStorage.clear();
    loginResponse = new Subject<AuthenticationResponse>();
    registrationResponse = new Subject<AuthenticationResponse>();
    routeData = { authMode: 'login' };
    await TestBed.configureTestingModule({
      imports: [AuthPageComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              data: routeData,
              queryParamMap: convertToParamMap({}),
            },
          },
        },
        {
          provide: AuthenticationApiService,
          useValue: {
            login: () => loginResponse,
            registerCustomer: () => registrationResponse,
          },
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(AuthPageComponent);
  });
  afterEach(() => sessionStorage.clear());

  it('displays workspace selection after a successful multi-role login response', () => {
    fixture.detectChanges();
    fixture.componentInstance.email = 'user@example.com';
    fixture.componentInstance.password = 'password';
    fixture.componentInstance.submitLogin();

    loginResponse.next({
      id: '00000000-0000-0000-0000-000000000001',
      fullName: 'Test User',
      email: 'user@example.com',
      roles: ['Customer', 'Admin'],
      accessToken: 'access-token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    loginResponse.complete();
    fixture.detectChanges();

    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain('Choose a workspace');
    expect(content).toContain('Customer workspace');
    expect(content).toContain('Administrator workspace');
    expect(content).not.toContain('ACCOUNT ACCESS');
  });

  it('toggles login password visibility', () => {
    fixture.detectChanges();
    const input = fixture.nativeElement.querySelector('#login-password') as HTMLInputElement;
    const button = fixture.nativeElement.querySelector(
      '.password-visibility-button',
    ) as HTMLButtonElement;

    expect(input.type).toBe('password');
    button.click();
    fixture.detectChanges();
    expect(input.type).toBe('text');
    expect(button.getAttribute('aria-label')).toBe('Hide password');

    button.click();
    fixture.detectChanges();
    expect(input.type).toBe('password');
  });

  it('leaves the registration loading state after a successful API response', () => {
    fixture.destroy();
    routeData.authMode = 'customer-registration';
    fixture = TestBed.createComponent(AuthPageComponent);
    fixture.detectChanges();
    fixture.componentInstance.fullName = 'Arun Nair';
    fixture.componentInstance.email = 'arun.customer01@example.com';
    fixture.componentInstance.password = 'Password123!';
    fixture.componentInstance.submitRegistration();

    expect(fixture.componentInstance.isSubmitting).toBe(true);

    registrationResponse.next({
      id: '00000000-0000-0000-0000-000000000002',
      fullName: 'Arun Nair',
      email: 'arun.customer01@example.com',
      roles: ['Customer'],
      accessToken: 'registration-access-token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    registrationResponse.complete();
    fixture.detectChanges();

    expect(fixture.componentInstance.isSubmitting).toBe(false);
    expect(fixture.componentInstance.registrationSubmitted).toBe(true);
    expect(TestBed.inject(AuthSessionService).hasRole('customer')).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Account created');
    expect(fixture.nativeElement.textContent).toContain('Open customer workspace');
    expect(fixture.nativeElement.textContent).not.toContain('Creating account');
    expect(fixture.nativeElement.querySelector('.password-visibility-button')).toBeNull();
  });
});
