// <copyright file="workspace-page.component.ts" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>
import { ChangeDetectorRef, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  catchError,
  distinctUntilChanged,
  EMPTY,
  finalize,
  forkJoin,
  map,
  Subject,
  switchMap,
  takeUntil,
} from 'rxjs';
import {
  DiscoveryApiService,
  ProviderDiscoveryDetail,
  ProviderDiscoveryItem,
  ProviderReview,
  ProviderSearchRequest,
  ServiceCatalogCategory,
  ServiceCatalogItem,
} from './core/api/discovery-api.service';
import {
  backendErrorMessage,
  backendFieldErrors,
  isApiHttpError,
} from './core/http/api-http-error';
import {
  ProviderApiService,
  ProviderAvailability,
  ProviderProfile,
  ProviderService,
  ProviderServiceArea,
} from './core/api/provider-api.service';
import { ReviewApiService } from './core/api/review-api.service';
import {
  AdminApiService,
  ProviderVerification,
  VerificationStatus,
} from './core/api/admin-api.service';
import { AuthSessionService } from './core/auth/auth-session.service';
import {
  RequestUnderstandingApiService,
  RequestUnderstandingResult,
} from './core/api/request-understanding-api.service';
import {
  BookingApiService,
  BookingResponse,
  CreateServiceRequest,
  ServiceRequestResponse,
  ServiceRequestUrgency,
} from './core/api/booking-api.service';
import { PageId, ROLE_LABELS, WorkspaceRole } from './workspace-navigation';

interface Metric {
  label: string;
  value: string;
  detail: string;
}

interface ProviderServiceRow {
  serviceId: string;
  serviceName: string;
  categoryId: string;
  categoryName: string;
  experienceYears: number;
  startingPrice: number | null;
  selected: boolean;
}

@Component({
  selector: 'app-workspace-page',
  templateUrl: './workspace-page.component.html',
  styleUrl: './workspace-page.component.css',
  imports: [FormsModule, NgTemplateOutlet, RouterLink],
})
export class WorkspacePageComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly discoveryApi = inject(DiscoveryApiService);
  private readonly providerApi = inject(ProviderApiService);
  private readonly bookingApi = inject(BookingApiService);
  private readonly reviewApi = inject(ReviewApiService);
  private readonly adminApi = inject(AdminApiService);
  private readonly authSession = inject(AuthSessionService);
  private readonly requestUnderstandingApi = inject(RequestUnderstandingApiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly discoverySearchRequests = new Subject<ProviderSearchRequest | null>();
  private readonly providerDetailRequests = new Subject<string | null>();
  private readonly bookingWorkflowCancel = new Subject<void>();
  private bookingWorkflowGeneration = 0;
  private readonly providerReviewRequests = new Subject<{
    providerId: string;
    page: number;
  } | null>();

  readonly role = this.route.snapshot.data['role'] as WorkspaceRole;
  readonly pageId = this.route.snapshot.data['pageId'] as PageId;
  readonly title = this.route.snapshot.data['title'] as string;
  readonly description = this.route.snapshot.data['description'] as string;
  readonly roleLabel = ROLE_LABELS[this.role];
  providerId = this.route.snapshot.paramMap.get('providerId');

  get categories(): string[] {
    return ['All services', ...this.discoveryCategories.map((category) => category.name)];
  }

  discoveryCategories: ServiceCatalogCategory[] = [];
  discoveryProviders: ProviderDiscoveryItem[] = [];
  providerDetail: ProviderDiscoveryDetail | null = null;
  providerReviews: ProviderReview[] = [];
  providerProfile: ProviderProfile | null = null;
  providerServiceRows: ProviderServiceRow[] = [];
  providerServices: ProviderService[] = [];
  providerServiceAreas: ProviderServiceArea[] = [];
  providerAvailability: ProviderAvailability[] = [];
  providerProfileForm = {
    bio: '',
    locality: '',
    city: '',
    state: '',
    country: '',
    postalCode: '',
  };
  providerLoading = false;
  providerSaving = false;
  providerError = '';
  providerSuccess = '';
  providerFieldErrors: Record<string, string[]> = {};
  bookingSubmitting = false;
  bookingError = '';
  bookingFieldErrors: Record<string, string[]> = {};
  createdServiceRequest: ServiceRequestResponse | null = null;
  createdBooking: BookingResponse | null = null;
  bookingSelectedServiceId = '';
  bookingOriginalDescription = '';
  bookingProblemDescription = '';
  bookingUrgency: ServiceRequestUrgency | '' = '';
  bookingPreferredDate = '';
  bookingPreferredStartTime = '10:00:00';
  bookingPreferredEndTime = '11:00:00';
  bookingTimeZoneId = Intl.DateTimeFormat().resolvedOptions().timeZone || '';
  bookingLocality = '';
  bookingCity = '';
  bookingState = '';
  bookingCountry = '';
  bookingPostalCode = '';
  bookingLatitude: number | null = null;
  bookingLongitude: number | null = null;
  aiRequestText = '';
  aiUnderstandingLoading = false;
  aiUnderstandingError = '';
  aiUnderstandingResult: RequestUnderstandingResult | null = null;
  discoveryLoading = false;
  catalogueLoading = false;
  detailLoading = false;
  reviewsLoading = false;
  catalogueError = '';
  discoveryError = '';
  detailError = '';
  reviewsError = '';
  discoverySearched = false;
  discoveryTotalCount = 0;
  discoveryPage = 1;
  readonly discoveryPageSize = 20;
  reviewPage = 1;
  reviewPageSize = 20;
  reviewTotalCount = 0;

  customerBookings: BookingResponse[] = [];
  providerBookings: BookingResponse[] = [];
  providerNames = new Map<string, string>();
  customerBookingsLoading = false;
  customerBookingsError = '';
  providerBookingsLoading = false;
  providerBookingsError = '';
  customerReviewLoading = false;
  customerReviewError = '';
  customerReviewSuccess = '';
  selectedReviewBookingId = '';
  verificationRequests: ProviderVerification[] = [];
  verificationLoading = false;
  verificationError = '';
  verificationSavingId: string | null = null;
  verificationRemarks: Record<string, string> = {};
  verificationFilter: VerificationStatus = 'Pending';

  searchQuery = '';
  selectedCategoryId = '';
  selectedServiceId = '';
  searchCity = '';
  selectedDayOfWeek = '';
  notice = '';
  reviewComment = '';
  reviewRating = 5;
  get profileName(): string {
    return this.providerProfile?.fullName
      ?? this.authSession.session()?.fullName
      ?? 'User';
  }

  get profileEmail(): string {
    return this.providerProfile?.email
      ?? this.authSession.session()?.email
      ?? 'Not available';
  }

  constructor() {
    this.discoverySearchRequests
      .pipe(
        switchMap((search) => {
          if (!search) {
            this.discoveryLoading = false;
            this.changeDetector.markForCheck();
            return EMPTY;
          }

          this.discoveryLoading = true;
          this.discoveryError = '';
          this.changeDetector.markForCheck();
          return this.discoveryApi.searchProviders(search).pipe(
            catchError((error: unknown) => {
              this.discoveryProviders = [];
              this.discoveryTotalCount = 0;
              this.discoveryLoading = false;
              this.discoveryError = this.apiError(
                error,
                'Providers could not be loaded for these filters.',
              );
              this.changeDetector.markForCheck();
              return EMPTY;
            }),
            finalize(() => {
              this.discoveryLoading = false;
              this.changeDetector.markForCheck();
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.discoveryLoading = false;
        this.discoveryProviders = result.items;
        this.discoveryTotalCount = result.totalCount;
        this.discoveryPage = result.page;
        this.changeDetector.markForCheck();
      });

    this.providerDetailRequests
      .pipe(
        switchMap((providerId) => {
          if (!providerId) {
            this.detailLoading = false;
            this.changeDetector.markForCheck();
            return EMPTY;
          }

          this.detailLoading = true;
          this.detailError = '';
          this.changeDetector.markForCheck();
          return this.discoveryApi.getProvider(providerId).pipe(
            catchError((error: unknown) => {
              this.providerDetail = null;
              this.detailError = this.apiError(error, 'This provider could not be loaded.');
              this.changeDetector.markForCheck();
              return EMPTY;
            }),
            finalize(() => {
              this.detailLoading = false;
              this.changeDetector.markForCheck();
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((provider) => {
        this.providerDetail = provider;
        if (
          !provider.services.some(
            (service) => service.serviceId === this.bookingSelectedServiceId,
          )
        ) {
          this.bookingSelectedServiceId = provider.services[0]?.serviceId ?? '';
        }
        this.changeDetector.markForCheck();
      });

    this.providerReviewRequests
      .pipe(
        switchMap((request) => {
          if (!request) {
            this.reviewsLoading = false;
            this.changeDetector.markForCheck();
            return EMPTY;
          }

          this.reviewsLoading = true;
          this.reviewsError = '';
          this.changeDetector.markForCheck();
          return this.discoveryApi.getProviderReviews(
            request.providerId,
            request.page,
            this.reviewPageSize,
          ).pipe(
            catchError((error: unknown) => {
              this.providerReviews = [];
              this.reviewTotalCount = 0;
              this.reviewsError = this.apiError(error, 'Provider reviews could not be loaded.');
              this.changeDetector.markForCheck();
              return EMPTY;
            }),
            finalize(() => {
              this.reviewsLoading = false;
              this.changeDetector.markForCheck();
            }),
          );
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        this.providerReviews = result.items;
        this.reviewTotalCount = result.totalCount;
        this.reviewPage = result.page;
        this.changeDetector.markForCheck();
      });

    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        this.searchQuery = params.get('q') ?? '';
        if (this.pageId === 'customer-services') {
          this.selectedCategoryId = params.get('categoryId') ?? '';
          this.selectedServiceId = params.get('serviceId') ?? '';
          this.searchCity = params.get('city') ?? '';
          this.selectedDayOfWeek = params.get('dayOfWeek') ?? '';
          this.discoveryPage = Number(params.get('page')) || 1;
          if (
            this.selectedCategoryId ||
            this.selectedServiceId ||
            this.searchCity.trim()
          ) {
            this.loadProviders();
          } else {
            this.discoverySearched = false;
            this.discoveryProviders = [];
            this.discoveryTotalCount = 0;
            this.discoveryError = '';
            this.discoverySearchRequests.next(null);
          }
        } else if (this.pageId === 'booking-form') {
          this.bookingSelectedServiceId = params.get('serviceId') ?? '';
        }
      });

    this.route.paramMap
      .pipe(
        map((params) => params.get('providerId')),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((providerId) => {
        this.providerId = providerId;
        this.resetProviderState();

        const routeServiceId = this.route.snapshot.queryParamMap.get('serviceId') ?? '';
        this.resetBookingState(routeServiceId);
        if (this.pageId === 'provider-details' && providerId) {
          this.loadProviderDetail();
          this.loadProviderReviews(1);
        } else if (this.pageId === 'booking-form' && providerId) {
          this.loadProviderDetail();
        }
      });

    if (
      this.pageId === 'customer-services' ||
      this.pageId === 'customer-dashboard'
    ) {
      this.loadCatalogue();
    }
    if (
      this.pageId === 'customer-dashboard' ||
      this.pageId === 'customer-bookings' ||
      this.pageId === 'customer-reviews'
    ) {
      this.loadCustomerBookings();
    } else if (this.pageId === 'provider-dashboard') {
      this.loadProviderDashboard();
      this.loadProviderBookings();
    } else if (this.pageId === 'provider-services') {
      this.loadProviderServices();
    } else if (this.pageId === 'provider-profile') {
      this.loadProviderProfilePage();
    } else if (this.pageId === 'provider-requests') {
      this.loadProviderBookings();
    } else if (
      this.pageId === 'admin-dashboard' ||
      this.pageId === 'admin-verification'
    ) {
      this.loadProviderVerifications();
    }
  }

  get serviceDiscoveryUrl(): string {
    return this.role === 'guest' ? '/services' : '/customer/services';
  }

  providerDetailsUrl(providerId: string): string[] {
    return this.role === 'guest' ? ['/providers', providerId] : ['/customer/providers', providerId];
  }

  bookingUrl(providerId: string): string[] {
    return this.role === 'guest' ? ['/login'] : ['/customer/booking', providerId];
  }

  bookingLoginQuery(
    providerId: string,
    serviceId: string | undefined = this.selectedServiceId,
  ): Record<string, string> {
    const query = new URLSearchParams({ requiredRole: 'customer' });
    const bookingUrl = new URL(`/customer/booking/${providerId}`, 'http://near-me-help.local');
    if (serviceId) {
      bookingUrl.searchParams.set('serviceId', serviceId);
    }
    query.set('returnUrl', `${bookingUrl.pathname}${bookingUrl.search}`);
    return Object.fromEntries(query.entries());
  }

  reviewLoginQuery(): Record<string, string> {
    return { returnUrl: '/customer/reviews', requiredRole: 'customer' };
  }

  get profileInitials(): string {
    return this.profileName
      .split(' ')
      .map((part) => part[0] ?? '')
      .join('');
  }

  get displayTitle(): string {
    return this.pageId === 'customer-dashboard'
      ? `Welcome back, ${this.authSession.session()?.fullName ?? 'customer'}`
      : this.title;
  }

  get catalogueServices(): ServiceCatalogItem[] {
    const selectedCategory = this.discoveryCategories.find(
      (category) => category.id === this.selectedCategoryId,
    );
    return selectedCategory?.services ?? [];
  }

  get selectedProviderServices(): ProviderServiceRow[] {
    return this.providerServiceRows.filter((service) => service.selected);
  }

  get bookingService(): ProviderDiscoveryItem['services'][number] | null {
    return this.providerDetail?.services.find(
      (service) => service.serviceId === this.bookingSelectedServiceId,
    ) ?? null;
  }

  get bookingFieldErrorEntries(): Array<[string, string[]]> {
    return Object.entries(this.bookingFieldErrors);
  }

  get preferredTimeOrderInvalid(): boolean {
    const start = this.timeToSeconds(this.bookingPreferredStartTime);
    const end = this.timeToSeconds(this.bookingPreferredEndTime);
    return start !== null && end !== null && end <= start;
  }

  get activeProviderServices(): ProviderService[] {
    return this.providerServices.filter((service) => service.isActive);
  }

  get pendingProviderBookingsCount(): number {
    return this.providerBookings.filter((booking) => booking.status === 'Pending').length;
  }

  get inactiveProviderServices(): ProviderService[] {
    return this.providerServices.filter((service) => !service.isActive);
  }

  get providerFieldErrorEntries(): Array<[string, string[]]> {
    return Object.entries(this.providerFieldErrors);
  }

  get discoveryTotalPages(): number {
    return Math.max(1, Math.ceil(this.discoveryTotalCount / this.discoveryPageSize));
  }

  get reviewTotalPages(): number {
    return Math.max(1, Math.ceil(this.reviewTotalCount / this.reviewPageSize));
  }

  get metrics(): Metric[] {
    switch (this.pageId) {
      case 'customer-dashboard':
        return [
          {
            label: 'Total bookings',
            value: this.customerBookingsLoading ? '…' : String(this.customerBookings.length),
            detail: 'Returned for your account',
          },
          {
            label: 'Active bookings',
            value: this.customerBookingsLoading
              ? '…'
              : String(this.customerBookings.filter((booking) =>
                booking.status === 'Pending' || booking.status === 'Accepted').length),
            detail: 'Pending or accepted',
          },
        ];
      case 'admin-dashboard':
        return [
          {
            label: 'Pending verifications',
            value: this.verificationLoading ? '…' : String(this.verificationRequests.length),
            detail: 'Provider applications awaiting a decision',
          },
        ];
      default:
        return [];
    }
  }

  submitBooking(): void {
    const providerId = this.providerId;
    if (this.bookingSubmitting || this.createdBooking || !providerId || this.preferredTimeOrderInvalid) {
      if (this.preferredTimeOrderInvalid) {
        this.bookingFieldErrors = {
          PreferredEndTime: ['Preferred end time must be after the start time.'],
        };
      }
      return;
    }

    const generation = ++this.bookingWorkflowGeneration;
    this.bookingSubmitting = true;
    this.bookingError = '';
    this.bookingFieldErrors = {};
    this.changeDetector.markForCheck();

    if (this.createdServiceRequest) {
      this.createBookingForRequest(this.createdServiceRequest, providerId, generation);
      return;
    }

    this.bookingApi.createServiceRequest(this.serviceRequestPayload())
      .pipe(
        takeUntil(this.bookingWorkflowCancel),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (serviceRequest) => {
          if (!this.isCurrentBookingWorkflow(providerId, generation)) {
            return;
          }
          this.createdServiceRequest = serviceRequest;
          this.createBookingForRequest(serviceRequest, providerId, generation);
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          if (this.isCurrentBookingWorkflow(providerId, generation)) {
            this.handleBookingError(
              error,
              'The service request could not be created.',
            );
            this.changeDetector.markForCheck();
          }
        },
      });
  }

  understandRequest(): void {
    const request = this.aiRequestText.trim();
    if (!request) {
      this.aiUnderstandingError = 'Describe the service you need before using the preview.';
      this.changeDetector.markForCheck();
      return;
    }

    this.aiUnderstandingLoading = true;
    this.aiUnderstandingError = '';
    this.aiUnderstandingResult = null;
    this.changeDetector.markForCheck();

    this.requestUnderstandingApi.understand(request)
      .pipe(finalize(() => {
        this.aiUnderstandingLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (result) => {
          this.aiUnderstandingResult = result;
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.aiUnderstandingError =
            isApiHttpError(error) && error.status === 503
              ? 'The local AI request-understanding service is unavailable. Make sure it is running.'
              : this.apiError(error, 'The AI preview could not understand this request.');
          this.changeDetector.markForCheck();
        },
      });
  }

  private createBookingForRequest(
    serviceRequest: ServiceRequestResponse,
    providerId: string,
    generation: number,
  ): void {
    this.bookingApi.createBooking(serviceRequest.id, providerId)
      .pipe(
        takeUntil(this.bookingWorkflowCancel),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => {
          if (this.isCurrentBookingWorkflow(providerId, generation)) {
            this.bookingSubmitting = false;
            this.changeDetector.markForCheck();
          }
        }),
      )
      .subscribe({
        next: (booking) => {
          if (!this.isCurrentBookingWorkflow(providerId, generation)) {
            return;
          }
          this.createdBooking = booking;
          this.bookingError = '';
          this.bookingFieldErrors = {};
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          if (this.isCurrentBookingWorkflow(providerId, generation)) {
            this.handleBookingError(
              error,
              'The service request was created, but the booking could not be created.',
            );
            this.changeDetector.markForCheck();
          }
        },
      });
  }

  bookingFieldMessages(field: string): string[] {
    return this.bookingFieldErrors[field] ?? [];
  }

  private serviceRequestPayload(): CreateServiceRequest {
    const service = this.bookingService;
    return {
      originalDescription: this.bookingOriginalDescription.trim(),
      categoryId: service?.categoryId ?? null,
      serviceId: service?.serviceId ?? null,
      problemDescription: this.optionalBookingValue(this.bookingProblemDescription),
      urgency: this.bookingUrgency || null,
      preferredDate: this.bookingPreferredDate,
      preferredStartTime: this.wallClockTime(this.bookingPreferredStartTime),
      preferredEndTime: this.wallClockTime(this.bookingPreferredEndTime),
      timeZoneId: this.bookingTimeZoneId.trim(),
      locality: this.optionalBookingValue(this.bookingLocality),
      city: this.bookingCity.trim(),
      state: this.bookingState.trim(),
      country: this.bookingCountry.trim(),
      postalCode: this.optionalBookingValue(this.bookingPostalCode),
      latitude: this.bookingLatitude,
      longitude: this.bookingLongitude,
    };
  }

  private optionalBookingValue(value: string): string | null {
    const trimmed = value.trim();
    return trimmed ? trimmed : null;
  }

  private timeToSeconds(value: string): number | null {
    const match = /^(\d{2}):(\d{2})(?::(\d{2}))?$/.exec(value);
    if (!match) {
      return null;
    }

    const hours = Number(match[1]);
    const minutes = Number(match[2]);
    const seconds = Number(match[3] ?? 0);
    if (hours > 23 || minutes > 59 || seconds > 59) {
      return null;
    }

    return hours * 3600 + minutes * 60 + seconds;
  }

  private handleBookingError(error: unknown, fallback: string): void {
    this.bookingSubmitting = false;
    this.bookingFieldErrors = backendFieldErrors(error);
    const providerUnavailable = this.bookingFieldErrors['ProviderId']?.some((message) =>
      message.includes('not available for the complete requested date and time range'),
    );
    if (providerUnavailable) {
      delete this.bookingFieldErrors['ProviderId'];
      this.bookingError =
        'The provider is not available at the selected date and time. Please choose another time within their availability.';
    } else {
      this.bookingError = isApiHttpError(error) && error.status === 409
        ? 'A pending or accepted booking already exists for this service request.'
        : this.apiError(error, fallback);
    }
    this.changeDetector.markForCheck();
  }

  private resetBookingState(routeServiceId = ''): void {
    this.bookingWorkflowCancel.next();
    this.bookingWorkflowGeneration++;
    this.bookingSelectedServiceId = routeServiceId;
    this.bookingOriginalDescription = '';
    this.bookingProblemDescription = '';
    this.bookingUrgency = '';
    this.bookingPreferredDate = '';
    this.bookingPreferredStartTime = '10:00:00';
    this.bookingPreferredEndTime = '11:00:00';
    this.bookingLocality = '';
    this.bookingCity = '';
    this.bookingState = '';
    this.bookingCountry = '';
    this.bookingPostalCode = '';
    this.bookingLatitude = null;
    this.bookingLongitude = null;
    this.createdServiceRequest = null;
    this.createdBooking = null;
    this.bookingError = '';
    this.bookingFieldErrors = {};
    this.bookingSubmitting = false;
  }

  private isCurrentBookingWorkflow(providerId: string, generation: number): boolean {
    return this.providerId === providerId && this.bookingWorkflowGeneration === generation;
  }

  loadCatalogue(): void {
    this.catalogueLoading = true;
    this.catalogueError = '';
    this.discoveryApi.getServiceCatalog()
      .pipe(finalize(() => {
        this.catalogueLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (categories) => {
          this.discoveryCategories = categories;
          if (
            this.selectedCategoryId &&
            !categories.some((category) => category.id === this.selectedCategoryId)
          ) {
            this.selectedCategoryId = '';
            this.selectedServiceId = '';
          }
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.catalogueError = this.apiError(
            error,
            'The service catalogue could not be loaded.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  loadCustomerBookings(): void {
    this.customerBookingsLoading = true;
    this.customerBookingsError = '';
    this.bookingApi.getCustomerBookings()
      .pipe(finalize(() => {
        this.customerBookingsLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (bookings) => {
          this.customerBookings = bookings;
          this.loadProviderNames(bookings);
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.customerBookings = [];
          this.customerBookingsError = this.apiError(error, 'Your bookings could not be loaded.');
          this.changeDetector.markForCheck();
        },
      });
  }

  loadProviderBookings(): void {
    this.providerBookingsLoading = true;
    this.providerBookingsError = '';
    this.bookingApi.getProviderBookings()
      .pipe(finalize(() => {
        this.providerBookingsLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (bookings) => {
          this.providerBookings = bookings;
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.providerBookings = [];
          this.providerBookingsError = this.apiError(
            error,
            'Provider booking requests could not be loaded.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  updateProviderBooking(bookingId: string, action: 'accept' | 'reject' | 'complete'): void {
    this.providerBookingsLoading = true;
    this.providerBookingsError = '';
    const request = action === 'accept'
      ? this.bookingApi.acceptProviderBooking(bookingId)
      : action === 'reject'
        ? this.bookingApi.rejectProviderBooking(bookingId)
        : this.bookingApi.completeProviderBooking(bookingId);

    request
      .pipe(finalize(() => {
        this.providerBookingsLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (booking) => {
          this.providerBookingsLoading = false;
          this.providerBookings = this.providerBookings.map((current) =>
            current.id === booking.id ? booking : current,
          );
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.providerBookingsLoading = false;
          this.providerBookingsError = this.apiError(
            error,
            `Booking could not be updated.`,
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  loadProviderVerifications(status: VerificationStatus = this.verificationFilter): void {
    this.verificationFilter = status;
    this.verificationLoading = true;
    this.verificationError = '';
    this.adminApi.getProviderVerifications(status)
      .pipe(finalize(() => {
        this.verificationLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (requests) => {
          this.verificationRequests = requests;
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.verificationRequests = [];
          this.verificationError = this.apiError(
            error,
            'Provider verifications could not be loaded.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  updateProviderVerification(
    request: ProviderVerification,
    status: 'Approved' | 'Rejected' | 'MoreInformationRequired',
  ): void {
    this.verificationSavingId = request.providerId;
    this.verificationError = '';
    const remarks = this.verificationRemarks[request.providerId]?.trim() || null;
    this.adminApi.updateProviderVerification(request.providerId, status, remarks)
      .pipe(finalize(() => {
        this.verificationSavingId = null;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: () => {
          this.loadProviderVerifications();
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.verificationError = this.apiError(
            error,
            'Provider verification could not be updated.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  private loadProviderNames(bookings: BookingResponse[]): void {
    const ids = [...new Set(bookings.map((booking) => booking.providerId))]
      .filter((id) => !this.providerNames.has(id));
    for (const id of ids) {
      this.discoveryApi.getProvider(id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (provider) => {
            this.providerNames.set(id, provider.fullName);
            this.changeDetector.markForCheck();
          },
          error: () => {
            this.providerNames.set(id, 'Provider name unavailable');
            this.changeDetector.markForCheck();
          },
        });
    }
  }

  providerName(providerId: string): string {
    return this.providerNames.get(providerId) ?? 'Loading provider…';
  }

  bookingDateTime(booking: BookingResponse): string {
    return `${booking.serviceRequest.preferredDate} · ${this.formatTime(booking.serviceRequest.preferredStartTime)}`;
  }

  get completedCustomerBookings(): BookingResponse[] {
    return this.customerBookings.filter((booking) =>
      booking.status === 'Completed' &&
      !booking.hasReview
    );
  }

  get upcomingCustomerBooking(): BookingResponse | undefined {
    return this.customerBookings
      .filter((booking) =>
        booking.status === 'Pending' || booking.status === 'Accepted')
      .sort((left, right) =>
        `${left.serviceRequest.preferredDate}${left.serviceRequest.preferredStartTime}`
          .localeCompare(
            `${right.serviceRequest.preferredDate}${right.serviceRequest.preferredStartTime}`,
          ),
      )[0];
  }

  loadProviderDashboard(): void {
    this.providerLoading = true;
    this.providerError = '';
    forkJoin({
      profile: this.providerApi.getProfile(),
      services: this.providerApi.getServices(),
    })
      .pipe(finalize(() => {
        this.providerLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: ({ profile, services }) => {
          this.providerProfile = profile;
          this.providerServices = services;
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.providerError = this.apiError(
            error,
            'Provider workspace data could not be loaded.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  loadProviderServices(): void {
    this.providerLoading = true;
    this.providerError = '';
    forkJoin({
      catalog: this.providerApi.getCatalog(),
      services: this.providerApi.getServices(),
    })
      .pipe(finalize(() => {
        this.providerLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: ({ catalog, services }) => {
          const selected = new Map(services.map((service) => [service.serviceId, service]));
          this.providerServiceRows = catalog.flatMap((category) =>
            category.services.map((service) => ({
              serviceId: service.id,
              serviceName: service.name,
              categoryId: category.id,
              categoryName: category.name,
              experienceYears: selected.get(service.id)?.experienceYears ?? 0,
              startingPrice: selected.get(service.id)?.startingPrice ?? null,
              selected: selected.get(service.id)?.isActive ?? false,
            })),
          );
          this.providerServices = services;
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.providerError = this.apiError(
            error,
            'Provider services could not be loaded.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  saveProviderServices(): void {
    this.clearProviderFeedback();
    this.providerSaving = true;
    const selections = this.selectedProviderServices.map((service) => ({
      serviceId: service.serviceId,
      experienceYears: service.experienceYears,
      startingPrice: service.startingPrice,
    }));

    this.providerApi.replaceServices(selections)
      .pipe(finalize(() => {
        this.providerSaving = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (services) => {
          const saved = new Map(services.map((service) => [service.serviceId, service]));
          this.providerServiceRows = this.providerServiceRows.map((service) => {
            const savedService = saved.get(service.serviceId);
            return savedService
              ? {
                  ...service,
                  selected: savedService.isActive,
                  experienceYears: savedService.experienceYears,
                  startingPrice: savedService.startingPrice,
                }
              : service;
          });
          this.providerServices = services;
          this.providerSuccess = 'Provider services were saved.';
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.setProviderError(
            error,
            'Provider services could not be saved.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  loadProviderProfilePage(): void {
    this.providerLoading = true;
    this.providerError = '';
    forkJoin({
      profile: this.providerApi.getProfile(),
      areas: this.providerApi.getServiceAreas(),
      availability: this.providerApi.getAvailability(),
    })
      .pipe(finalize(() => {
        this.providerLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: ({ profile, areas, availability }) => {
          this.providerProfile = profile;
          this.providerProfileForm = {
            bio: profile.bio ?? '',
            locality: profile.locality ?? '',
            city: profile.city ?? '',
            state: profile.state ?? '',
            country: profile.country ?? '',
            postalCode: profile.postalCode ?? '',
          };
          this.providerServiceAreas = [...areas];
          this.providerAvailability = [...availability];
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.providerError = this.apiError(
            error,
            'Provider profile data could not be loaded.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  saveProviderProfile(): void {
    this.clearProviderFeedback();
    this.providerSaving = true;
    this.providerApi.updateProfile({
      bio: this.optionalProfileValue(this.providerProfileForm.bio),
      locality: this.optionalProfileValue(this.providerProfileForm.locality),
      city: this.optionalProfileValue(this.providerProfileForm.city),
      state: this.optionalProfileValue(this.providerProfileForm.state),
      country: this.optionalProfileValue(this.providerProfileForm.country),
      postalCode: this.optionalProfileValue(this.providerProfileForm.postalCode),
    })
      .pipe(finalize(() => {
        this.providerSaving = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (profile) => {
          this.providerProfile = profile;
          this.providerSuccess = 'Provider profile was saved.';
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.setProviderError(
            error,
            'Provider profile could not be saved.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  addServiceArea(): void {
    this.providerServiceAreas.push({
      locality: '',
      city: '',
      state: '',
      country: '',
      postalCode: '',
    });
  }

  removeServiceArea(index: number): void {
    this.providerServiceAreas.splice(index, 1);
  }

  saveServiceAreas(): void {
    this.clearProviderFeedback();
    this.providerSaving = true;
    this.providerApi.replaceServiceAreas(this.providerServiceAreas.map((area) => ({
      locality: this.optionalProfileValue(area.locality),
      city: area.city.trim(),
      state: area.state.trim(),
      country: area.country.trim(),
      postalCode: this.optionalProfileValue(area.postalCode),
    })))
      .pipe(finalize(() => {
        this.providerSaving = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (areas) => {
          this.providerServiceAreas = [...areas];
          this.providerSuccess = 'Service areas were saved.';
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.setProviderError(
            error,
            'Service areas could not be saved.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  addAvailability(): void {
    this.providerAvailability.push({
      dayOfWeek: 'Monday',
      startTime: '09:00:00',
      endTime: '17:00:00',
    });
  }

  removeAvailability(index: number): void {
    this.providerAvailability.splice(index, 1);
  }

  saveAvailability(): void {
    this.clearProviderFeedback();
    this.providerSaving = true;
    this.providerApi.replaceAvailability(this.providerAvailability.map((interval) => ({
      dayOfWeek: interval.dayOfWeek,
      startTime: this.wallClockTime(interval.startTime),
      endTime: this.wallClockTime(interval.endTime),
    })))
      .pipe(finalize(() => {
        this.providerSaving = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: (availability) => {
          this.providerAvailability = [...availability];
          this.providerSuccess = 'Availability was saved.';
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.setProviderError(
            error,
            'Availability could not be saved.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  providerFieldMessages(field: string): string[] {
    return this.providerFieldErrors[field] ?? [];
  }

  private optionalProfileValue(value: string | null): string | null {
    const trimmed = value?.trim();
    return trimmed ? trimmed : null;
  }

  private wallClockTime(value: string): string {
    return value.length === 5 ? `${value}:00` : value;
  }

  private clearProviderFeedback(): void {
    this.providerError = '';
    this.providerSuccess = '';
    this.providerFieldErrors = {};
  }

  private setProviderError(error: unknown, fallback: string): void {
    this.providerFieldErrors = backendFieldErrors(error);
    this.providerError = this.apiError(error, fallback);
  }

  onCategoryChange(): void {
    this.selectedServiceId = '';
  }

  searchProviders(page = 1): void {
    this.discoveryPage = Math.max(1, page);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        categoryId: this.selectedCategoryId || null,
        serviceId: this.selectedServiceId || null,
        city: this.searchCity.trim() || null,
        dayOfWeek: this.selectedDayOfWeek || null,
        page: this.discoveryPage,
      },
      queryParamsHandling: '',
    });
  }

  loadProviders(): void {
    if (
      !this.selectedCategoryId &&
      !this.selectedServiceId &&
      !this.searchCity.trim()
    ) {
      this.discoverySearched = false;
      this.discoveryProviders = [];
      this.discoveryTotalCount = 0;
      this.discoveryError = '';
      this.discoverySearchRequests.next(null);
      return;
    }

    this.discoverySearched = true;
    this.discoverySearchRequests.next({
      serviceId: this.selectedServiceId || undefined,
      categoryId: this.selectedServiceId ? undefined : this.selectedCategoryId || undefined,
      city: this.searchCity.trim() || undefined,
      dayOfWeek: this.selectedDayOfWeek || undefined,
      page: this.discoveryPage,
      pageSize: this.discoveryPageSize,
    });
  }

  loadProviderDetail(): void {
    this.providerDetailRequests.next(this.providerId);
  }

  loadProviderReviews(page = this.reviewPage): void {
    const providerId = this.providerId;
    if (!providerId) {
      this.providerReviewRequests.next(null);
      return;
    }

    this.reviewPage = Math.max(1, page);
    this.providerReviewRequests.next({
      providerId,
      page: this.reviewPage,
    });
  }

  private resetProviderState(): void {
    this.providerDetail = null;
    this.providerReviews = [];
    this.detailError = '';
    this.reviewsError = '';
    this.reviewPage = 1;
    this.reviewTotalCount = 0;
  }

  providerInitials(name: string): string {
    return name
      .split(' ')
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase() ?? '')
      .join('');
  }

  providerLocation(provider: ProviderDiscoveryItem): string {
    const location = provider.location ?? provider.serviceAreas[0];
    if (!location) {
      return 'Service area not provided';
    }

    return [location.locality, location.city, location.state, location.country]
      .filter(Boolean)
      .join(', ');
  }

  serviceLocation(location: { locality: string | null; city: string; state: string; country: string; postalCode: string | null }): string {
    return [
      location.locality,
      location.city,
      location.state,
      location.country,
      location.postalCode,
    ].filter(Boolean).join(', ');
  }

  serviceNames(provider: ProviderDiscoveryItem): string {
    return provider.services.map((service) => service.name).join(', ');
  }

  startingPrice(provider: ProviderDiscoveryItem): string {
    const matching = provider.services
      .filter((service) => !this.selectedServiceId || service.serviceId === this.selectedServiceId)
      .filter((service) => !this.selectedCategoryId || service.categoryId === this.selectedCategoryId);
    const prices = matching
      .map((service) => service.startingPrice)
      .filter((price): price is number => price !== null)
      .sort((left, right) => left - right);
    return prices.length ? `Starting price: ${prices[0]}` : 'Pricing available on request';
  }

  formatTime(time: string): string {
    const [hours = '00', minutes = '00'] = time.split(':');
    return `${hours}:${minutes}`;
  }

  formatDate(value: string): string {
    const date = new Date(value);
    return Number.isNaN(date.getTime())
      ? value
      : date.toLocaleDateString();
  }

  private apiError(error: unknown, fallback: string): string {
    const fieldErrors = backendFieldErrors(error);
    return backendErrorMessage(error)
      ?? Object.values(fieldErrors).flat()[0]
      ?? fallback;
  }

  submitReview(): void {
    if (!this.selectedReviewBookingId) {
      this.customerReviewError = 'Select a completed booking before submitting a review.';
      return;
    }
    const bookingId = this.selectedReviewBookingId;
    this.customerReviewLoading = true;
    this.customerReviewError = '';
    this.customerReviewSuccess = '';
    this.reviewApi.submit(bookingId, {
      rating: this.reviewRating,
      comment: this.reviewComment.trim() || null,
    })
      .pipe(finalize(() => {
        this.customerReviewLoading = false;
        this.changeDetector.markForCheck();
      }))
      .subscribe({
        next: () => {
          this.customerBookings = this.customerBookings.map((booking) =>
            booking.id === bookingId ? { ...booking, hasReview: true } : booking,
          );
          this.customerReviewSuccess = 'Your review was submitted successfully.';
          this.reviewComment = '';
          this.selectedReviewBookingId = '';
          this.changeDetector.markForCheck();
        },
        error: (error: unknown) => {
          this.customerReviewError = isApiHttpError(error) && error.status === 409
            ? 'This booking may already have a review or may no longer be eligible for review.'
            : this.apiError(error, 'The review could not be submitted.');
          this.changeDetector.markForCheck();
        },
      });
  }

  statusClass(status: string): string {
    switch (status.toLowerCase()) {
      case 'confirmed':
      case 'completed':
      case 'verified':
      case 'active':
      case 'resolved':
        return 'status-positive';
      case 'pending':
      case 'in review':
      case 'needs information':
        return 'status-pending';
      case 'cancelled':
      case 'declined':
      case 'rejected':
      case 'open':
        return 'status-attention';
      default:
        return 'status-neutral';
    }
  }

}
