// <copyright file="NotificationType.cs" justification="For M.Tech final year academic dissertation">
// Copyright (c) 2026-2027 Sreeparvathy K
// </copyright>

namespace LocalService.Domain.Notifications;

public enum NotificationType
{
    NewBookingRequest,
    BookingAccepted,
    BookingRejected,
    BookingCancelledByCustomer,
    BookingCancelledByProvider,
    BookingCompleted,
    ReviewSubmitted,
    ReviewUpdated,
    ProviderVerificationApproved,
    ProviderVerificationRejected,
    ProviderVerificationRequested,
    ProviderVerificationResubmitted,
}
