// <copyright file="customer-dashboard.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { provideLocationMocks } from '@angular/common/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { AdminApiService } from './core/api/admin-api.service';
import {
  BookingApiService,
  BookingResponse,
  BookingStatus,
} from './core/api/booking-api.service';
import { DiscoveryApiService } from './core/api/discovery-api.service';
import { ProviderApiService } from './core/api/provider-api.service';
import { ReviewApiService } from './core/api/review-api.service';
import { AuthSessionService } from './core/auth/auth-session.service';
import { ApiHttpError } from './core/http/api-http-error';
import { RequestUnderstandingApiService } from './core/api/request-understanding-api.service';
import { WorkspacePageComponent } from './workspace-page.component';

describe('Customer dashboard bookings', () => {
  let fixture: ComponentFixture<WorkspacePageComponent>;
  let component: WorkspacePageComponent;
  let bookingResponses: Subject<BookingResponse[]>;

  beforeEach(async () => {
    sessionStorage.clear();
    bookingResponses = new Subject<BookingResponse[]>();
    await TestBed.configureTestingModule({
      imports: [WorkspacePageComponent],
      providers: [
        provideRouter([]),
        provideLocationMocks(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              data: {
                role: 'customer',
                pageId: 'customer-dashboard',
                title: 'Welcome back',
                description: 'Dashboard',
              },
              queryParamMap: convertToParamMap({}),
              paramMap: convertToParamMap({}),
            },
            queryParamMap: of(convertToParamMap({})),
            paramMap: of(convertToParamMap({})),
          },
        },
        {
          provide: BookingApiService,
          useValue: { getCustomerBookings: () => bookingResponses },
        },
        {
          provide: DiscoveryApiService,
          useValue: {
            getServiceCatalog: () => of([]),
            getProvider: () => of({
              providerId: 'provider-one',
              fullName: 'Test Provider',
              bio: null,
              location: null,
              services: [],
              serviceAreas: [],
              availability: [],
            }),
          },
        },
        { provide: ProviderApiService, useValue: {} },
        { provide: ReviewApiService, useValue: {} },
        { provide: AdminApiService, useValue: {} },
        { provide: RequestUnderstandingApiService, useValue: {} },
      ],
    }).compileComponents();

    TestBed.inject(AuthSessionService).start({
      id: 'customer-one',
      fullName: 'Test Customer',
      email: 'testcustomer01@example.com',
      roles: ['Customer'],
      accessToken: 'token',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });

    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => sessionStorage.clear());

  it('shows one total and zero active bookings for a completed-only response', () => {
    bookingResponses.next([booking('one', 'Completed')]);
    bookingResponses.complete();
    fixture.detectChanges();

    expect(component.customerBookingsLoading).toBe(false);
    expect(component.customerBookings.length).toBe(1);
    expect(component.metrics.map((metric) => metric.value).slice(0, 2)).toEqual(['1', '0']);
    expect(fixture.nativeElement.textContent).toContain(
      'No upcoming confirmed appointments.',
    );
    expect(fixture.nativeElement.textContent).not.toContain(
      'Loading your upcoming booking',
    );
  });

  it('shows pending and accepted bookings as active', () => {
    bookingResponses.next([
      booking('pending', 'Pending'),
      booking('accepted', 'Accepted'),
      booking('completed', 'Completed'),
      booking('rejected', 'Rejected'),
      booking('cancelled', 'Cancelled'),
    ]);
    bookingResponses.complete();
    fixture.detectChanges();

    expect(component.metrics.map((metric) => metric.value).slice(0, 2)).toEqual(['5', '2']);
    expect(component.upcomingCustomerBooking?.status).toBe('Pending');
  });

  it('clears loading for an empty response', () => {
    bookingResponses.next([]);
    bookingResponses.complete();
    fixture.detectChanges();

    expect(component.customerBookingsLoading).toBe(false);
    expect(component.metrics[0]?.value).toBe('0');
    expect(fixture.nativeElement.textContent).toContain(
      'No upcoming confirmed appointments.',
    );
  });

  it('clears loading and shows retry on an API failure', () => {
    bookingResponses.error({
      status: 500,
      backendError: { title: 'Booking lookup failed' },
      originalError: {},
    } as unknown as ApiHttpError);
    fixture.detectChanges();

    expect(component.customerBookingsLoading).toBe(false);
    expect(component.customerBookingsError).toBe('Your bookings could not be loaded.');
    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain('Retry');
    expect(content).not.toContain('Loading your upcoming booking');
  });

  it('does not render booking IDs on the customer bookings page', () => {
    const id = '6ae94cc7-7a30-4a06-adb8-e18a39227eac';
    bookingResponses.next([booking(id, 'Completed')]);
    bookingResponses.complete();
    (component as unknown as { pageId: string }).pageId = 'customer-bookings';
    fixture.detectChanges();

    expect(component.customerBookings[0]?.id).toBe(id);
    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain('Fan Installation');
    expect(content).not.toContain(id);
  });

  function booking(id: string, status: BookingStatus): BookingResponse {
    return {
      id,
      serviceRequestId: `request-${id}`,
      providerId: 'provider-one',
      status,
      providerResponseAt: null,
      cancellationActor: null,
      cancellationReason: null,
      cancelledAt: null,
      completedAt: status === 'Completed' ? '2026-12-06T12:00:00Z' : null,
      createdAt: '2026-12-01T12:00:00Z',
      updatedAt: '2026-12-01T12:00:00Z',
      hasReview: false,
      serviceRequest: {
        id: `request-${id}`,
        originalDescription: 'Repair service',
        categoryId: 'category-one',
        categoryName: 'Plumbing',
        serviceId: 'service-one',
        serviceName: 'Fan Installation',
        status: status === 'Completed' ? 'Completed' : 'Open',
        preferredDate: '2030-01-10',
        preferredStartTime: '10:00:00',
        preferredEndTime: '11:00:00',
        timeZoneId: 'Asia/Kolkata',
        locality: null,
        city: 'Bengaluru',
        state: 'Karnataka',
        country: 'India',
        postalCode: null,
      },
    };
  }
});
