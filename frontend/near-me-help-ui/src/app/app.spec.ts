// <copyright file="app.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { By } from '@angular/platform-browser';
import { of, Subject } from 'rxjs';
import { App } from './app';
import { routes } from './app.routes';
import { AuthSessionService } from './core/auth/auth-session.service';
import { AuthenticationResponse } from './core/api/authentication-api.service';
import { BackendRole } from './workspace-navigation';
import { DefaultHeaderComponent } from './default-header.component';
import { DiscoveryApiService } from './core/api/discovery-api.service';
import { API_CONFIG } from './core/api/api-config';
import { ProviderApiService } from './core/api/provider-api.service';
import { BookingApiService } from './core/api/booking-api.service';
import { AdminApiService } from './core/api/admin-api.service';
import { ReviewApiService } from './core/api/review-api.service';
import { WorkspacePageComponent } from './workspace-page.component';
import { NotificationApiService } from './core/api/notification-api.service';

describe('App', () => {
  beforeEach(async () => {
    sessionStorage.clear();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        { provide: API_CONFIG, useValue: { baseUrl: '/api' } },
        {
          provide: DiscoveryApiService,
          useValue: {
            getServiceCatalog: () => of([]),
            searchProviders: () => of({ page: 1, pageSize: 20, totalCount: 0, items: [] }),
            getProvider: () => of({
              providerId: '00000000-0000-0000-0000-000000000010',
              fullName: 'Test Provider',
              bio: null,
              location: null,
              services: [{
                serviceId: '00000000-0000-0000-0000-000000000020',
                name: 'Tap repair',
                categoryId: '00000000-0000-0000-0000-000000000030',
                categoryName: 'Plumbing',
                experienceYears: 3,
                startingPrice: 500,
              }],
              serviceAreas: [],
              availability: [],
            }),
            getProviderReviews: () => of({
              page: 1,
              pageSize: 20,
              totalCount: 0,
              items: [],
            }),
          },
        },
        {
          provide: ProviderApiService,
          useValue: {
            getProfile: () => of({
              fullName: 'Test User',
              email: 'test@example.com',
              bio: null,
              locality: null,
              city: 'Bengaluru',
              state: 'Karnataka',
              country: 'India',
              postalCode: null,
              verificationStatus: 'Approved',
            }),
            getServices: () => of([]),
            getServiceAreas: () => of([]),
            getAvailability: () => of([]),
            updateProfile: () => of(providerProfile()),
          },
        },
        {
          provide: BookingApiService,
          useValue: {
            getCustomerBookings: () => of([]),
            getProviderBookings: () => of([]),
          },
        },
        {
          provide: AdminApiService,
          useValue: {
            getProviderVerifications: () => of([]),
          },
        },
        {
          provide: ReviewApiService,
          useValue: {},
        },
        {
          provide: NotificationApiService,
          useValue: {
            getNotifications: (workspace: string) => of({
              page: 1,
              pageSize: 20,
              totalCount: 0,
              items: [],
            }),
            getUnreadCount: (workspace: string) => of({ unreadCount: 0 }),
            markAsRead: () => of(),
            markAllAsRead: () => of({ updatedCount: 0 }),
          },
        },
      ],
    })
      .compileComponents();
  });

  afterEach(() => sessionStorage.clear());

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('should render the authenticated customer dashboard', async () => {
    const fixture = TestBed.createComponent(App);
    startSession(['Customer']);

    await TestBed.inject(Router).navigateByUrl('/customer/dashboard');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('h1')?.textContent).toContain('Welcome back, Test User');
  });

  it('should expose only workspaces allowed by the authenticated roles', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    startSession(['Customer', 'Provider']);

    await router.navigateByUrl('/customer/dashboard');
    fixture.detectChanges();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const roleSelector = compiled.querySelector<HTMLSelectElement>('#workspace-role');
    const header = fixture.debugElement.query(By.directive(DefaultHeaderComponent))
      .componentInstance as DefaultHeaderComponent;

    expect(header.fullName).toBe('Test User');
    expect(header.profileInitials).toBe('TU');
    expect(roleSelector?.selectedOptions.length).toBe(1);
    expect([...roleSelector!.options].map((option) => option.value)).toEqual([
      'customer',
      'provider',
    ]);

    roleSelector!.value = 'provider';
    roleSelector!.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(router.url).toBe('/provider/dashboard');
    const providerHeader = fixture.debugElement.query(By.directive(DefaultHeaderComponent))
      .componentInstance as DefaultHeaderComponent;
    expect(providerHeader.activeRole).toBe('provider');
  });

  it('should redirect authenticated users without the required role', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    startSession(['Provider']);

    await router.navigateByUrl('/admin/verification');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(router.url).toContain('/provider/dashboard');
    expect(router.parseUrl(router.url).queryParams['accessDenied']).toBe('admin');
  });

  it('should finish provider dashboard loading and show the implemented booking workflow', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    const profile = new Subject<ReturnType<typeof providerProfile>>();
    const services = new Subject<never[]>();
    vi.spyOn(TestBed.inject(ProviderApiService), 'getProfile')
      .mockReturnValue(profile);
    vi.spyOn(TestBed.inject(ProviderApiService), 'getServices')
      .mockReturnValue(services);
    startSession(['Provider']);

    await router.navigateByUrl('/provider/dashboard');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Loading profile status');
    expect(fixture.nativeElement.textContent).toContain('Loading your services');

    profile.next(providerProfile());
    services.next([]);
    services.complete();
    profile.complete();
    fixture.detectChanges();
    await fixture.whenStable();

    const content = fixture.nativeElement.textContent as string;
    expect(content).not.toContain('Loading profile status');
    expect(content).not.toContain('Loading your services');
    expect(content).not.toContain('Booking workflow integration is pending');
    expect(content).toContain('Open booking requests');
  });

  it('should leave the saving state after provider profile updates complete', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    const saveResponse = new Subject<ReturnType<typeof providerProfile>>();
    vi.spyOn(TestBed.inject(ProviderApiService), 'updateProfile')
      .mockReturnValue(saveResponse);
    startSession(['Provider']);

    await router.navigateByUrl('/provider/profile');
    fixture.detectChanges();
    await fixture.whenStable();

    const component = fixture.debugElement.query(
      By.directive(WorkspacePageComponent),
    ).componentInstance;
    component.saveProviderProfile();
    expect(component.providerSaving).toBe(true);

    saveResponse.next(providerProfile());
    saveResponse.complete();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(component.providerSaving).toBe(false);
    expect(fixture.nativeElement.textContent).toContain('Provider profile was saved.');
    expect(fixture.nativeElement.textContent).not.toContain('Saving…');
  });

  it('should finish loading provider verification tasks on the admin dashboard', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    const verifications = new Subject<never[]>();
    vi.spyOn(TestBed.inject(AdminApiService), 'getProviderVerifications')
      .mockReturnValue(verifications);
    startSession(['Admin']);

    await router.navigateByUrl('/admin/dashboard');
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Loading provider applications');

    verifications.next([]);
    verifications.complete();
    fixture.detectChanges();
    await fixture.whenStable();

    const content = fixture.nativeElement.textContent as string;
    expect(content).not.toContain('Loading provider applications');
    expect(content).toContain('Provider applications');
    expect(content).toContain('0 pending profiles');
  });

  it('should show public home and service discovery without a session', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('Find trusted local help for your everyday needs');
    await router.navigateByUrl('/services');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(router.url).toBe('/services');
    expect(fixture.nativeElement.textContent).toContain('Find a local professional');
    expect(fixture.nativeElement.textContent).toContain('Choose a category, service or city');
  });

  it('should stop showing the provider loading state when an initial filtered search returns', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    const response = new Subject<{
      page: number;
      pageSize: number;
      totalCount: number;
      items: [];
    }>();
    vi.spyOn(TestBed.inject(DiscoveryApiService), 'searchProviders')
      .mockReturnValue(response.asObservable());

    await router.navigateByUrl('/services?categoryId=category-1&page=1');
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Loading approved providers');

    response.next({ page: 1, pageSize: 20, totalCount: 0, items: [] });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).not.toContain('Loading approved providers');
    expect(fixture.nativeElement.textContent).toContain('0 providers found');
    expect(fixture.nativeElement.textContent).toContain('No providers match those filters');
  });

  it('should send guests to sign in and restore an allowed booking return URL', async () => {
    const fixture = TestBed.createComponent(App);
    const router = TestBed.inject(Router);
    const providerId = '00000000-0000-0000-0000-000000000010';
    const serviceId = '00000000-0000-0000-0000-000000000020';
    const bookingUrl = `/customer/booking/${providerId}?serviceId=${serviceId}`;
    await router.navigateByUrl(bookingUrl);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(router.url).toContain('/login');
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe(bookingUrl);
    expect(router.parseUrl(router.url).queryParams['requiredRole']).toBe('customer');

    startSession(['Customer']);
    await router.navigateByUrl(
      router.parseUrl(router.url).queryParams['returnUrl'] as string,
    );
    fixture.detectChanges();
    await fixture.whenStable();

    expect(router.url).toBe(bookingUrl);
    expect(fixture.nativeElement.textContent).toContain('Appointment details');
  });

  function startSession(roles: BackendRole[]): void {
    TestBed.inject(AuthSessionService).start({
      id: '00000000-0000-0000-0000-000000000001',
      fullName: 'Test User',
      email: 'test@example.com',
      roles,
      accessToken: 'test-access-token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    } satisfies AuthenticationResponse);
  }

  function providerProfile() {
    return {
      fullName: 'Test User',
      email: 'test@example.com',
      bio: null,
      locality: null,
      city: 'Bengaluru',
      state: 'Karnataka',
      country: 'India',
      postalCode: null,
      verificationStatus: 'Approved' as const,
    };
  }
});
