// <copyright file="customer-reviews.spec.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { AdminApiService } from './core/api/admin-api.service';
import { RequestUnderstandingApiService } from './core/api/request-understanding-api.service';
import { BookingApiService, BookingResponse } from './core/api/booking-api.service';
import { DiscoveryApiService } from './core/api/discovery-api.service';
import { ProviderApiService } from './core/api/provider-api.service';
import { ReviewApiService, ReviewResponse } from './core/api/review-api.service';
import { ApiHttpError } from './core/http/api-http-error';
import { WorkspacePageComponent } from './workspace-page.component';

describe('Customer reviews page', () => {
  let fixture: ComponentFixture<WorkspacePageComponent>;
  let component: WorkspacePageComponent;
  let reviewResponse: Subject<ReviewResponse>;
  let bookingResponses: BookingResponse[];

  beforeEach(async () => {
    reviewResponse = new Subject<ReviewResponse>();
    bookingResponses = [completedBooking()];
    await TestBed.configureTestingModule({
      imports: [WorkspacePageComponent],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              data: {
                role: 'customer',
                pageId: 'customer-reviews',
                title: 'Reviews',
                description: 'Reviews',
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
          useValue: { getCustomerBookings: () => of(bookingResponses) },
        },
        {
          provide: ReviewApiService,
          useValue: { submit: () => reviewResponse },
        },
        {
          provide: DiscoveryApiService,
          useValue: {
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
        { provide: AdminApiService, useValue: {} },
        { provide: RequestUnderstandingApiService, useValue: {} },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('removes a booking from eligible reviews after successful submission', () => {
    component.selectedReviewBookingId = 'booking-one';
    component.reviewRating = 5;
    component.reviewComment = 'Good service';
    component.submitReview();
    reviewResponse.next(review());
    reviewResponse.complete();
    fixture.detectChanges();

    expect(component.customerBookings[0]?.hasReview).toBe(true);
    expect(component.completedCustomerBookings).toEqual([]);
    expect(component.customerReviewSuccess).toBe('Your review was submitted successfully.');
    expect(component.customerReviewLoading).toBe(false);
  });

  it('shows a broad eligibility message for duplicate 409 responses', () => {
    component.selectedReviewBookingId = 'booking-one';
    component.submitReview();
    reviewResponse.error(new ApiHttpError(new HttpErrorResponse({
      status: 409,
      statusText: 'Conflict',
      url: '/api/bookings/booking-one/review',
    })));
    fixture.detectChanges();

    expect(component.customerReviewError).toBe(
      'This booking may already have a review or may no longer be eligible for review.',
    );
    expect(component.customerBookings[0]?.hasReview).toBe(false);
    expect(component.completedCustomerBookings.length).toBe(1);
    expect(component.customerReviewLoading).toBe(false);
  });

  it('renders only the review submission section', () => {
    const content = fixture.nativeElement.textContent as string;
    expect(content).toContain('Leave a review');
    expect(content).not.toContain('Your review history');
  });

  it('does not offer a completed booking with an existing review', () => {
    fixture.destroy();
    bookingResponses = [completedBooking(true)];
    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    expect(component.completedCustomerBookings).toEqual([]);
  });

  it('keeps a submitted booking ineligible after navigation away and back', () => {
    component.selectedReviewBookingId = 'booking-one';
    component.submitReview();
    reviewResponse.next(review());
    reviewResponse.complete();
    fixture.detectChanges();

    fixture.destroy();
    bookingResponses = [completedBooking(true)];
    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    expect(component.completedCustomerBookings).toEqual([]);
  });

  it('keeps a reviewed booking ineligible after browser refresh', () => {
    fixture.destroy();
    sessionStorage.clear();
    bookingResponses = [completedBooking(true)];
    fixture = TestBed.createComponent(WorkspacePageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    expect(component.completedCustomerBookings).toEqual([]);
  });

  function completedBooking(hasReview = false): BookingResponse {
    return {
      id: 'booking-one',
      serviceRequestId: 'request-one',
      providerId: 'provider-one',
      status: 'Completed',
      providerResponseAt: null,
      cancellationActor: null,
      cancellationReason: null,
      cancelledAt: null,
      completedAt: '2026-12-06T12:00:00Z',
      createdAt: '2026-12-01T12:00:00Z',
      updatedAt: '2026-12-06T12:00:00Z',
      hasReview,
      serviceRequest: {
        id: 'request-one',
        originalDescription: 'Fan installation',
        categoryId: 'category-one',
        categoryName: 'Electrical',
        serviceId: 'service-one',
        serviceName: 'Fan Installation',
        status: 'Completed',
        preferredDate: '2026-12-06',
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

  function review(): ReviewResponse {
    return {
      id: 'review-one',
      bookingId: 'booking-one',
      rating: 5,
      comment: 'Good service',
      createdAt: '2026-12-07T00:00:00Z',
      updatedAt: '2026-12-07T00:00:00Z',
    };
  }
});
