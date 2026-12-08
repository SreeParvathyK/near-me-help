// <copyright file="auth-page.component.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import {
  AuthenticationApiService,
  AuthenticationResponse,
  ProviderRegistrationRequest,
} from './core/api/authentication-api.service';
import { AuthSessionService } from './core/auth/auth-session.service';
import {
  backendErrorMessage,
  BackendFieldErrors,
  backendFieldErrors,
  isApiHttpError,
} from './core/http/api-http-error';
import { AppRole, isAppRole, ROLE_LABELS } from './workspace-navigation';

type AuthMode = 'login' | 'customer-registration' | 'provider-registration';

@Component({
  selector: 'app-auth-page',
  templateUrl: './auth-page.component.html',
  styleUrl: './auth-page.component.css',
  imports: [FormsModule, RouterLink],
})
export class AuthPageComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly authApi = inject(AuthenticationApiService);
  private readonly authSession = inject(AuthSessionService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly mode = this.route.snapshot.data['authMode'] as AuthMode;
  readonly isLogin = this.mode === 'login';
  readonly isProviderRegistration = this.mode === 'provider-registration';
  readonly roleIsRequired = isAppRole(
    this.route.snapshot.queryParamMap.get('requiredRole') ?? '',
  );
  readonly roleLabels = ROLE_LABELS;

  fullName = '';
  email = '';
  password = '';
  passwordVisible = false;
  city = '';
  state = '';
  country = '';
  bio = '';
  locality = '';
  postalCode = '';
  acceptedTerms = false;
  registrationSubmitted = false;
  isSubmitting = false;
  message = '';
  errorMessage = '';
  fieldErrors: BackendFieldErrors = {};
  workspaceChoices: AppRole[] = [];

  get requiredRole(): AppRole | null {
    const role = this.route.snapshot.queryParamMap.get('requiredRole');
    return isAppRole(role ?? '') ? role as AppRole : null;
  }

  get requiredRoleLabel(): string | null {
    return this.requiredRole ? this.roleLabels[this.requiredRole] : null;
  }

  submitLogin(): void {
    this.clearErrors();
    this.isSubmitting = true;
    this.authApi.login({ email: this.email, password: this.password })
      .pipe(finalize(() => this.isSubmitting = false))
      .subscribe({
        next: (response) => {
          this.completeLogin(response);
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.handleRequestError(error, 'login');
          this.changeDetector.markForCheck();
        },
      });
  }

  submitRegistration(): void {
    this.clearErrors();
    this.isSubmitting = true;
    const request$ = this.isProviderRegistration
      ? this.authApi.registerProvider(this.providerRegistrationRequest())
      : this.authApi.registerCustomer({
          fullName: this.fullName,
          email: this.email,
          password: this.password,
        });

    request$
      .pipe(finalize(() => {
        this.isSubmitting = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (response) => {
          this.authSession.start(response);
          if (!this.authSession.isAuthenticated()) {
            this.errorMessage = 'The registration succeeded but the returned session has expired.';
            this.changeDetector.markForCheck();
            return;
          }

          this.registrationSubmitted = true;
          this.workspaceChoices = this.authSession.workspaceRoles();
          this.message = this.isProviderRegistration
            ? 'Your provider account was created. The profile is Pending verification and is not yet approved for public discovery.'
            : 'Your customer account was created and is ready to use.';
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.handleRequestError(error, 'registration');
          this.changeDetector.markForCheck();
        },
      });
  }

  continueFromRegistration(): void {
    const role = this.workspaceChoices[0];
    if (role) {
      this.navigateToWorkspace(role);
    }
  }

  chooseWorkspace(role: AppRole): void {
    if (this.authSession.hasRole(role)) {
      this.navigateToWorkspace(role);
    }
  }

  fieldMessages(field: string): string[] {
    return this.fieldErrors[field] ?? [];
  }

  togglePasswordVisibility(): void {
    this.passwordVisible = !this.passwordVisible;
  }

  private completeLogin(response: AuthenticationResponse): void {
    this.authSession.start(response);
    const roles = this.authSession.workspaceRoles();
    if (roles.length === 0) {
      this.errorMessage = 'The account has no supported workspace role.';
      this.authSession.logout();
      return;
    }

    const returnUrl = this.safeReturnUrl(this.route.snapshot.queryParamMap.get('returnUrl'));
    const returnRole = this.roleFromReturnUrl(returnUrl);
    if (returnUrl && returnRole && this.authSession.hasRole(returnRole)) {
      void this.router.navigateByUrl(returnUrl);
      return;
    }

    if (this.requiredRole && !this.authSession.hasRole(this.requiredRole)) {
      this.errorMessage =
        `This account does not have ${this.roleLabels[this.requiredRole]} workspace access.`;
      this.workspaceChoices = roles;
      return;
    }

    if (this.requiredRole) {
      this.navigateToWorkspace(this.requiredRole);
    } else if (roles.length === 1) {
      this.navigateToWorkspace(roles[0]!);
    } else {
      this.workspaceChoices = roles;
    }
  }

  private providerRegistrationRequest(): ProviderRegistrationRequest {
    return {
      fullName: this.fullName,
      email: this.email,
      password: this.password,
      city: this.city,
      state: this.state,
      country: this.country,
      bio: this.optionalValue(this.bio),
      locality: this.optionalValue(this.locality),
      postalCode: this.optionalValue(this.postalCode),
    };
  }

  private optionalValue(value: string): string | undefined {
    const trimmed = value.trim();
    return trimmed.length > 0 ? trimmed : undefined;
  }

  private navigateToWorkspace(role: AppRole): void {
    void this.router.navigateByUrl(`/${role}/dashboard`);
  }

  private roleFromReturnUrl(url: string | null): AppRole | null {
    const role = url?.split('?')[0]?.split('/')[1] ?? '';
    return isAppRole(role) ? role : null;
  }

  private safeReturnUrl(value: string | null): string | null {
    return value?.startsWith('/') && !value.startsWith('//') ? value : null;
  }

  private handleRequestError(error: unknown, operation: 'login' | 'registration'): void {
    this.fieldErrors = backendFieldErrors(error);
    const problemMessage = backendErrorMessage(error);
    if (isApiHttpError(error) && error.status === 401) {
      this.errorMessage = 'Sign in failed. Check your email and password and try again.';
    } else if (isApiHttpError(error) && error.status === 409) {
      this.errorMessage = operation === 'registration'
        ? 'An account with this email address already exists.'
        : 'The request conflicts with the current account state.';
    } else if (problemMessage) {
      this.errorMessage = problemMessage;
    } else if (Object.keys(this.fieldErrors).length > 0) {
      this.errorMessage = 'Correct the highlighted fields and try again.';
    } else {
      this.errorMessage = 'The request could not be completed. Please try again.';
    }
  }

  private clearErrors(): void {
    this.errorMessage = '';
    this.fieldErrors = {};
  }
}
