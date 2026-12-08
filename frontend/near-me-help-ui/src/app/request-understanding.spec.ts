// <copyright file="request-understanding.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, of, Subject } from 'rxjs';
import { AdminApiService } from './core/api/admin-api.service';
import { BookingApiService } from './core/api/booking-api.service';
import { DiscoveryApiService } from './core/api/discovery-api.service';
import { ProviderApiService } from './core/api/provider-api.service';
import {
  RequestUnderstandingApiService,
  RequestUnderstandingResult,
} from './core/api/request-understanding-api.service';
import { ReviewApiService } from './core/api/review-api.service';
import { ApiHttpError } from './core/http/api-http-error';
import { WorkspacePageComponent } from './workspace-page.component';

describe('Customer request understanding', () => {
  const categoryId = 'category-plumbing-id';
  const serviceId = 'service-tap-repair-id';
  const routeData = {
    role: 'customer',
    pageId: 'customer-dashboard',
    title: 'Welcome back',
    description: 'Customer dashboard',
  };
  let fixture: ComponentFixture<WorkspacePageComponent>;
  let component: WorkspacePageComponent;
  let responses: Subject<RequestUnderstandingResult>;
  let understand: ReturnType<typeof vi.fn>;
  let createServiceRequest: ReturnType<typeof vi.fn>;
  let createBooking: ReturnType<typeof vi.fn>;
  let queryParamMap: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let paramMap: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let snapshotQueryParamMap: ReturnType<typeof convertToParamMap>;
  let snapshotParamMap: ReturnType<typeof convertToParamMap>;

  beforeEach(async () => {
    responses = new Subject<RequestUnderstandingResult>();
    understand = vi.fn(() => responses);
    createServiceRequest = vi.fn();
    createBooking = vi.fn();
    queryParamMap = new BehaviorSubject(convertToParamMap({}));
    paramMap = new BehaviorSubject(convertToParamMap({}));
    snapshotQueryParamMap = convertToParamMap({});
    snapshotParamMap = convertToParamMap({});
    routeData.role = 'customer';
    routeData.pageId = 'customer-dashboard';

    await TestBed.configureTestingModule({
      imports: [WorkspacePageComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              data: routeData,
              get queryParamMap() {
                return snapshotQueryParamMap;
              },
              get paramMap() {
                return snapshotParamMap;
              },
            },
            queryParamMap,
            paramMap,
          },
        },
        {
          provide: DiscoveryApiService,
          useValue: {
            getServiceCatalog: () => of([{
              id: categoryId,
              name: 'Home Maintenance',
              description: null,
              services: [{
                id: serviceId,
                name: 'Kitchen Faucet Repair',
                description: null,
              }],
            }]),
            getProvider: () => of({
              providerId: 'provider-one',
              fullName: 'Test Provider',
              bio: null,
              location: null,
              services: [{
                serviceId,
                name: 'Kitchen Faucet Repair',
                categoryId,
                categoryName: 'Home Maintenance',
                experienceYears: 2,
                startingPrice: 500,
              }],
              serviceAreas: [],
              availability: [],
            }),
          },
        },
        {
          provide: BookingApiService,
          useValue: {
            getCustomerBookings: () => of([]),
            getProviderBookings: () => of([]),
            createServiceRequest,
            createBooking,
          },
        },
        {
          provide: ProviderApiService,
          useValue: {
            getProfile: () => of({}),
            getServices: () => of([]),
          },
        },
        { provide: ReviewApiService, useValue: {} },
        {
          provide: AdminApiService,
          useValue: { getProviderVerifications: () => of([]) },
        },
        {
          provide: RequestUnderstandingApiService,
          useValue: { understand },
        },
      ],
    }).compileComponents();
  });

  afterEach(() => fixture?.destroy());

  it('accepts a successful catalogue category and service match', () => {
    renderPage();
    respondWith(matchedResult());

    expect(component.aiUnderstandingResult?.categoryId).toBe(categoryId);
    expect(component.aiUnderstandingResult?.serviceId).toBe(serviceId);
    expect(fixture.nativeElement.textContent).toContain('Leaking tap');
    expect(fixture.nativeElement.textContent).toContain('Home Maintenance');
    expect(fixture.nativeElement.textContent).toContain('Kitchen Faucet Repair');
    expect(fixture.nativeElement.textContent).toContain('Find Providers');
    expect(fixture.nativeElement.textContent).not.toContain("We couldn't confidently match");
  });

  it('uses database-backed names from the ASP.NET response', () => {
    renderPage();
    respondWith({
      ...matchedResult(),
      categoryName: 'Home Maintenance',
      serviceName: 'Kitchen Faucet Repair',
      problem: 'Leaking tap',
    });

    expect(fixture.nativeElement.textContent).toContain('Home Maintenance');
    expect(fixture.nativeElement.textContent).toContain('Kitchen Faucet Repair');
  });

  it('shows manual selection for a valid no-match response', () => {
    renderPage();
    respondWith({
      matched: false,
      categoryId: null,
      serviceId: null,
      categoryName: null,
      serviceName: null,
      problem: 'An unsupported service need',
      urgency: 'Medium',
    });

    expectNoCatalogueMatch();
  });

  it('safely falls back for an incomplete successful response', () => {
    renderPage();
    respondWith({
      ...matchedResult(),
      serviceId: null,
      serviceName: null,
      problem: 'Leaking tap',
    });

    expectNoCatalogueMatch();
  });

  it('validates blank natural-language input locally', () => {
    renderPage();
    component.aiRequestText = '   ';
    component.understandRequest();

    expect(understand).not.toHaveBeenCalled();
    expect(component.aiUnderstandingError).toContain('Describe the service');
  });

  it('shows an API-unavailable error', () => {
    renderPage();
    component.aiRequestText = 'Repair a leaking tap';
    component.understandRequest();
    responses.error(new ApiHttpError(new HttpErrorResponse({
      status: 503,
      statusText: 'Service Unavailable',
      error: { title: 'Request understanding service unavailable' },
    })));
    fixture.detectChanges();

    expect(component.aiUnderstandingError).toContain(
      'local AI request-understanding service is unavailable',
    );
    expect(component.aiUnderstandingLoading).toBe(false);
  });

  it('shows other AI API errors', () => {
    renderPage();
    component.aiRequestText = 'Repair a leaking tap';
    component.understandRequest();
    responses.error(new ApiHttpError(new HttpErrorResponse({
      status: 500,
      statusText: 'Internal Server Error',
      error: { title: 'The AI preview could not understand this request.' },
    })));
    fixture.detectChanges();

    expect(component.aiUnderstandingError).toContain(
      'AI preview could not understand this request',
    );
    expect(component.aiUnderstandingLoading).toBe(false);
  });

  it('shows AI only in the Customer dashboard, not Provider, Admin or booking pages', () => {
    renderPage();
    expect(fixture.nativeElement.querySelector('#ai-request-text')).not.toBeNull();

    fixture.destroy();
    routeData.role = 'provider';
    routeData.pageId = 'provider-dashboard';
    renderPage();
    expect(fixture.nativeElement.querySelector('#ai-request-text')).toBeNull();

    fixture.destroy();
    routeData.role = 'admin';
    routeData.pageId = 'admin-dashboard';
    renderPage();
    expect(fixture.nativeElement.querySelector('#ai-request-text')).toBeNull();

    fixture.destroy();
    routeData.role = 'customer';
    routeData.pageId = 'booking-form';
    snapshotQueryParamMap = convertToParamMap({ serviceId });
    snapshotParamMap = convertToParamMap({ providerId: 'provider-one' });
    queryParamMap.next(snapshotQueryParamMap);
    paramMap.next(snapshotParamMap);
    renderPage();
    expect(fixture.nativeElement.querySelector('#ai-request-text')).toBeNull();
  });

  it('uses matched catalogue IDs in Find Providers navigation without creating a booking', () => {
    renderPage();
    respondWith(matchedResult());

    const action = [...fixture.nativeElement.querySelectorAll('a')]
      .find((link: HTMLAnchorElement) => link.textContent?.trim() === 'Find Providers') as HTMLAnchorElement;
    expect(action?.getAttribute('href')).toBe(
      `/customer/services?categoryId=${categoryId}&serviceId=${serviceId}`,
    );
    expect(createServiceRequest).not.toHaveBeenCalled();
    expect(createBooking).not.toHaveBeenCalled();
    expect(component.createdServiceRequest).toBeNull();
    expect(component.createdBooking).toBeNull();
  });

  function renderPage(): void {
    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  function respondWith(result: RequestUnderstandingResult): void {
    component.aiRequestText = 'My kitchen tap is leaking badly.';
    component.understandRequest();
    responses.next(result);
    responses.complete();
    fixture.detectChanges();
  }

  function expectNoCatalogueMatch(): void {
    expect(fixture.nativeElement.textContent).toContain(
      "We couldn't confidently match your request to an available service. Please select a category and service manually.",
    );
    expect(fixture.nativeElement.textContent).toContain('Select manually');
    expect(fixture.nativeElement.textContent).not.toContain('Find Providers');
  }

  function matchedResult(): RequestUnderstandingResult {
    return {
      matched: true,
      categoryId,
      serviceId,
      categoryName: 'Home Maintenance',
      serviceName: 'Kitchen Faucet Repair',
      problem: 'Leaking tap',
      urgency: 'High',
    };
  }
});
