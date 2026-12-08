// <copyright file="workspace-booking.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, ParamMap, Router } from '@angular/router';
import { BehaviorSubject, of, Subject, throwError } from 'rxjs';
import { BookingApiService, BookingResponse, ServiceRequestResponse } from './core/api/booking-api.service';
import { DiscoveryApiService, ProviderDiscoveryDetail } from './core/api/discovery-api.service';
import { ProviderApiService } from './core/api/provider-api.service';
import { ReviewApiService } from './core/api/review-api.service';
import { AdminApiService } from './core/api/admin-api.service';
import { RequestUnderstandingApiService } from './core/api/request-understanding-api.service';
import { WorkspacePageComponent } from './workspace-page.component';
import { ApiHttpError } from './core/http/api-http-error';

describe('WorkspacePageComponent booking workflow', () => {
  const providerOne = '00000000-0000-0000-0000-000000000001';
  const providerTwo = '00000000-0000-0000-0000-000000000002';
  const serviceOne = '00000000-0000-0000-0000-000000000011';
  const serviceTwo = '00000000-0000-0000-0000-000000000012';

  let fixture: ComponentFixture<WorkspacePageComponent>;
  let component: WorkspacePageComponent;
  let paramMap: BehaviorSubject<ParamMap>;
  let queryParamMap: BehaviorSubject<ParamMap>;
  let snapshot: {
    data: Record<string, string>;
    queryParamMap: ParamMap;
    paramMap: ParamMap;
  };
  let createServiceRequest: ReturnType<typeof vi.fn>;
  let createBooking: ReturnType<typeof vi.fn>;
  let acceptProviderBooking: ReturnType<typeof vi.fn>;
  let providerRequests: Subject<ServiceRequestResponse>;
  let bookingRequests: Subject<BookingResponse>;

  beforeEach(async () => {
    paramMap = new BehaviorSubject(convertToParamMap({ providerId: providerOne }));
    queryParamMap = new BehaviorSubject(convertToParamMap({ serviceId: serviceOne }));
    snapshot = {
      data: {
        role: 'customer',
        pageId: 'booking-form',
        title: 'Request a booking',
        description: 'Booking',
      },
      queryParamMap: queryParamMap.value,
      paramMap: paramMap.value,
    };
    providerRequests = new Subject<ServiceRequestResponse>();
    bookingRequests = new Subject<BookingResponse>();
    createServiceRequest = vi.fn(() => providerRequests);
    createBooking = vi.fn(() => bookingRequests);
    acceptProviderBooking = vi.fn(() => bookingRequests);

    await TestBed.configureTestingModule({
      imports: [WorkspacePageComponent],
      providers: [
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot,
            queryParamMap,
            paramMap,
          },
        },
        {
          provide: Router,
          useValue: {
            navigate: vi.fn().mockResolvedValue(true),
          },
        },
        {
          provide: DiscoveryApiService,
          useValue: {
            getProvider: (providerId: string) => of(providerDetail(providerId)),
            getProviderReviews: () => of({
              page: 1,
              pageSize: 20,
              totalCount: 0,
              items: [],
            }),
          },
        },
        {
          provide: BookingApiService,
          useValue: { createServiceRequest, createBooking, acceptProviderBooking },
        },
        {
          provide: ProviderApiService,
          useValue: {},
        },
        {
          provide: ReviewApiService,
          useValue: {},
        },
        {
          provide: AdminApiService,
          useValue: {},
        },
        {
          provide: RequestUnderstandingApiService,
          useValue: {},
        },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    component.bookingOriginalDescription = 'Repair a tap';
    component.bookingPreferredDate = '2030-01-10';
    component.bookingCity = 'Bengaluru';
    component.bookingState = 'Karnataka';
    component.bookingCountry = 'India';
  });

  it('ignores service-request responses after the provider route changes', () => {
    component.submitBooking();
    changeProvider(providerTwo, serviceTwo);

    providerRequests.next(serviceRequest('old-request'));

    expect(createBooking).not.toHaveBeenCalled();
    expect(component.createdServiceRequest).toBeNull();
    expect(component.createdBooking).toBeNull();
  });

  it('ignores booking responses after the provider route changes', () => {
    component.submitBooking();
    providerRequests.next(serviceRequest('request-one'));
    expect(createBooking).toHaveBeenCalledWith('request-one', providerOne);

    changeProvider(providerTwo, serviceTwo);
    bookingRequests.next(booking('old-booking', providerOne));

    expect(component.createdBooking).toBeNull();
    expect(component.bookingSubmitting).toBe(false);
  });

  it('retries a partial workflow with the existing service request', () => {
    createServiceRequest.mockReturnValue(of(serviceRequest('request-one')));
    createBooking
      .mockReturnValueOnce(throwError(() => ({ status: 409 })))
      .mockReturnValueOnce(of(booking('booking-one', providerOne)));

    component.submitBooking();
    expect(component.createdServiceRequest?.id).toBe('request-one');
    expect(createServiceRequest).toHaveBeenCalledTimes(1);

    component.submitBooking();

    expect(createServiceRequest).toHaveBeenCalledTimes(1);
    expect(createBooking).toHaveBeenNthCalledWith(2, 'request-one', providerOne);
    expect(component.createdBooking?.id).toBe('booking-one');
  });

  it('renders completion immediately after the booking API succeeds', () => {
    component.submitBooking();
    providerRequests.next(serviceRequest('request-one'));
    bookingRequests.next(booking('booking-one', providerOne));
    bookingRequests.complete();
    fixture.detectChanges();

    expect(component.bookingSubmitting).toBe(false);
    expect(fixture.nativeElement.textContent).toContain('Booking request created.');
    expect(fixture.nativeElement.textContent).not.toContain('Submitting…');
  });

  it('stops provider booking loading as soon as an update response arrives', () => {
    changeProvider(providerOne, serviceOne);
    component.providerBookings = [booking('provider-booking', providerOne)];
    component.updateProviderBooking('provider-booking', 'accept');

    bookingRequests.next({
      ...booking('provider-booking', providerOne),
      status: 'Accepted',
    });
    fixture.detectChanges();

    expect(component.providerBookingsLoading).toBe(false);
    expect(component.providerBookings[0]?.status).toBe('Accepted');
  });

  it('locks service-request controls after partial success', () => {
    createServiceRequest.mockReturnValue(of(serviceRequest('request-one')));
    createBooking.mockReturnValue(throwError(() => ({ status: 400 })));
    component.submitBooking();
    fixture.detectChanges();

    const fieldset = fixture.nativeElement.querySelector('fieldset') as HTMLFieldSetElement;
    expect(fieldset?.disabled).toBe(true);
    expect(fixture.nativeElement.textContent).toContain(
      'Your original request details are kept while you retry the booking.',
    );
  });

  it('shows a friendly message when the provider is unavailable at the requested time', () => {
    createServiceRequest.mockReturnValue(of(serviceRequest('request-one')));
    createBooking.mockReturnValue(throwError(() => new ApiHttpError(new HttpErrorResponse({
      status: 400,
      statusText: 'Bad Request',
      error: {
        ProviderId: [
          'ProviderId is not available for the complete requested date and time range.',
        ],
      },
    }))));

    component.submitBooking();
    fixture.detectChanges();

    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain(
      'The provider is not available at the selected date and time.',
    );
    expect(content).toContain('Please choose another time within their availability.');
    expect(content).not.toContain('ProviderId');
    expect(content).not.toContain('request-one');
  });

  it('resets form values and preserves the new route service on provider change', () => {
    component.bookingProblemDescription = 'Old problem';
    component.bookingUrgency = 'High';
    component.bookingPreferredStartTime = '09:00';
    component.bookingLocality = 'Old locality';
    component.bookingLatitude = 12.5;
    component.createdServiceRequest = serviceRequest('old-request');

    changeProvider(providerTwo, serviceTwo);

    expect(component.bookingSelectedServiceId).toBe(serviceTwo);
    expect(component.bookingOriginalDescription).toBe('');
    expect(component.bookingProblemDescription).toBe('');
    expect(component.bookingUrgency).toBe('');
    expect(component.bookingPreferredDate).toBe('');
    expect(component.bookingPreferredStartTime).toBe('10:00:00');
    expect(component.bookingPreferredEndTime).toBe('11:00:00');
    expect(component.bookingLocality).toBe('');
    expect(component.bookingLatitude).toBeNull();
    expect(component.createdServiceRequest).toBeNull();
  });

  it('prevents submission when end time is not later than start time', () => {
    component.bookingPreferredStartTime = '12:00';
    component.bookingPreferredEndTime = '11:00';

    component.submitBooking();

    expect(createServiceRequest).not.toHaveBeenCalled();
    expect(component.bookingFieldMessages('PreferredEndTime')).toContain(
      'Preferred end time must be after the start time.',
    );
  });

  it('rejects equal times with different string formats', () => {
    component.bookingPreferredStartTime = '10:00';
    component.bookingPreferredEndTime = '10:00:00';

    expect(component.preferredTimeOrderInvalid).toBe(true);
    component.submitBooking();
    expect(createServiceRequest).not.toHaveBeenCalled();
  });

  it('accepts a valid later end time across mixed formats', () => {
    component.bookingPreferredStartTime = '10:00';
    component.bookingPreferredEndTime = '10:01:00';

    expect(component.preferredTimeOrderInvalid).toBe(false);
    component.submitBooking();
    expect(createServiceRequest).toHaveBeenCalledTimes(1);
  });

  it('cancels service-request subscription when destroyed', () => {
    component.submitBooking();
    expect(providerRequests.observed).toBe(true);

    fixture.destroy();

    expect(providerRequests.observed).toBe(false);
  });

  it('cancels booking subscription when destroyed', () => {
    component.submitBooking();
    providerRequests.next(serviceRequest('request-one'));
    expect(bookingRequests.observed).toBe(true);

    fixture.destroy();

    expect(bookingRequests.observed).toBe(false);
  });

  it('preserves serviceId in the login return URL', () => {
    const query = component.bookingLoginQuery(providerOne, serviceOne);

    expect(query['returnUrl']).toBe(
      `/customer/booking/${providerOne}?serviceId=${serviceOne}`,
    );
    expect(query['requiredRole']).toBe('customer');
  });

  function changeProvider(providerId: string, serviceId: string): void {
    const nextQuery = convertToParamMap({ serviceId });
    snapshot.queryParamMap = nextQuery;
    queryParamMap.next(nextQuery);
    const nextParams = convertToParamMap({ providerId });
    snapshot.paramMap = nextParams;
    paramMap.next(nextParams);
    fixture.detectChanges();
  }

  function providerDetail(providerId: string): ProviderDiscoveryDetail {
    const serviceId = providerId === providerOne ? serviceOne : serviceTwo;
    return {
      providerId,
      fullName: 'Provider',
      bio: null,
      location: null,
      services: [{
        serviceId,
        name: 'Tap repair',
        categoryId: '00000000-0000-0000-0000-000000000021',
        categoryName: 'Plumbing',
        experienceYears: 1,
        startingPrice: 500,
      }],
      serviceAreas: [],
      availability: [],
    };
  }

  function serviceRequest(id: string): ServiceRequestResponse {
    return {
      id,
      originalDescription: 'Repair a tap',
      categoryId: '00000000-0000-0000-0000-000000000021',
      categoryName: 'Plumbing',
      serviceId: serviceOne,
      serviceName: 'Tap repair',
      problemDescription: null,
      urgency: null,
      preferredDate: '2030-01-10',
      preferredStartTime: '10:00:00',
      preferredEndTime: '11:00:00',
      timeZoneId: 'Asia/Kolkata',
      locality: null,
      city: 'Bengaluru',
      state: 'Karnataka',
      country: 'India',
      postalCode: null,
      latitude: null,
      longitude: null,
      status: 'Open',
      createdAt: '2029-12-01T00:00:00Z',
      updatedAt: '2029-12-01T00:00:00Z',
    };
  }

  function booking(id: string, providerId: string): BookingResponse {
    return {
      id,
      serviceRequestId: 'request-one',
      providerId,
      status: 'Pending',
      providerResponseAt: null,
      cancellationActor: null,
      cancellationReason: null,
      cancelledAt: null,
      completedAt: null,
      createdAt: '2029-12-01T00:00:00Z',
      updatedAt: '2029-12-01T00:00:00Z',
      hasReview: false,
      serviceRequest: {
        id: 'request-one',
        originalDescription: 'Repair a tap',
        categoryId: '00000000-0000-0000-0000-000000000021',
        categoryName: 'Plumbing',
        serviceId: serviceOne,
        serviceName: 'Tap repair',
        status: 'Open',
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
