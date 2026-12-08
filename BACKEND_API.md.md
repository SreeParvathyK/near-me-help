# Near Me Help Backend API

This document describes the currently implemented .NET 10 Minimal API.
Route behavior is based on the source under `src/Api`.
It does not describe planned but unimplemented features.

Base route: `/api`

## Authentication

- Authentication uses ASP.NET Core Identity for user, password, role and claims management.
- API authentication uses JWT Bearer.
- The JWT is sent as `Authorization: Bearer <access-token>`.
- JWT configuration keys:
  - `Jwt:Issuer`
  - `Jwt:Audience`
  - `Jwt:SigningKey`
  - `Jwt:AccessTokenLifetimeMinutes`
- The signing key is read from configuration/User Secrets and must be valid Base64.
- Access-token lifetime is 30 minutes.
- JWT claims:
  - `sub`: `ApplicationUser.Id`
  - `email`: user email
  - `name`: full-name claim
  - `role`: one claim per assigned role
  - `jti`: unique token ID
- JWT validation checks issuer, audience, signing key and lifetime.
- Roles currently created by startup seeding:
  - `Customer`
  - `Provider`
  - `Admin`
- JWT Bearer is the default authenticate and challenge scheme.

An authenticated endpoint with no role requirement accepts any valid authenticated role.
Role names are exact and case-sensitive.

## CORS and Angular development

- The API source does not call `AddCors` or `UseCors`.
- No CORS allow-origin configuration is present.
- The Angular project has no proxy configuration file in the inspected source.
- Angular `angular.json` does not set a proxy file.
- Angular integrations should call the API origin directly during development unless CORS/proxy configuration is added later.

## Common response conventions

- `200 OK`: successful read or update.
- `201 Created`: successful create. Implemented registration/review endpoints use no `Location` header.
- `400 Bad Request`: field or request validation failure.
- `401 Unauthorized`: missing, malformed or invalid JWT.
- `403 Forbidden`: authenticated but missing a required role or resource ownership.
- `404 Not Found`: resource or profile not found, or notification not owned by the user.
- `409 Conflict`: invalid state transition, duplicate resource or unique-index conflict.
- `503 Service Unavailable`: database health check failure.

Field-level 400 responses use a JSON dictionary:

```json
{
  "FieldName": [
    "Error text"
  ]
}
```

Most missing-resource and state-conflict responses are empty typed `NotFound`/`Conflict` responses.
Database health failures use RFC 7807-style problem responses with a safe title and 503 status.

## Route summary

| Method | Route | Authorization | Purpose |
|---|---|---|---|
| GET | `/api/health` | Anonymous | API process status |
| GET | `/api/health/database` | Anonymous | PostgreSQL connectivity |
| POST | `/api/auth/register/customer` | Anonymous | Customer registration |
| POST | `/api/auth/register/provider` | Anonymous | Provider registration |
| POST | `/api/auth/login` | Anonymous | Shared login |
| GET | `/api/providers/me` | Provider | Get own provider profile |
| PUT | `/api/providers/me` | Provider | Replace editable provider profile fields |
| GET | `/api/providers/me/services` | Provider | Get own service selections |
| PUT | `/api/providers/me/services` | Provider | Replace own service selections |
| GET | `/api/providers/me/service-areas` | Provider | Get own service areas |
| PUT | `/api/providers/me/service-areas` | Provider | Replace own service areas |
| GET | `/api/providers/me/availability` | Provider | Get own availability |
| PUT | `/api/providers/me/availability` | Provider | Replace own availability |
| POST | `/api/providers/me/verification/resubmit` | Provider | Resubmit a MoreInformationRequired profile |
| GET | `/api/providers/me/bookings` | Provider | List own bookings |
| PUT | `/api/providers/me/bookings/{bookingId}/accept` | Provider | Accept a pending booking |
| PUT | `/api/providers/me/bookings/{bookingId}/reject` | Provider | Reject a pending booking |
| PUT | `/api/providers/me/bookings/{bookingId}/complete` | Provider | Complete an accepted booking |
| GET | `/api/services` | Anonymous | Active category/service catalog |
| GET | `/api/providers` | Anonymous | Search approved providers |
| GET | `/api/providers/{providerId}` | Anonymous | Approved provider detail |
| GET | `/api/providers/{providerId}/reviews` | Anonymous | Paginated provider reviews |
| POST | `/api/service-requests` | Customer | Create service request |
| GET | `/api/service-requests/me` | Customer | List own service requests |
| POST | `/api/service-requests/{requestId}/bookings` | Customer | Create a booking attempt |
| GET | `/api/bookings/me` | Customer | List own bookings |
| PUT | `/api/bookings/{bookingId}/cancel` | Customer or Provider | Cancel pending/accepted booking |
| POST | `/api/bookings/{bookingId}/review` | Customer | Submit one review for a completed booking |
| GET | `/api/admin/provider-verifications` | Admin | List provider verifications |
| GET | `/api/admin/provider-verifications/{providerId}` | Admin | View provider verification details |
| PUT | `/api/admin/provider-verifications/{providerId}` | Admin | Approve/reject/request more information |
| GET | `/api/notifications/me` | Any authenticated role | List own notifications |
| PUT | `/api/notifications/{notificationId}/read` | Any authenticated role | Mark one notification read |
| PUT | `/api/notifications/me/read-all` | Any authenticated role | Mark all unread notifications read |

## Health

### GET `/api/health`

Response 200:

```json
{
  "status": "running"
}
```

### GET `/api/health/database`

Response 200:

```json
{
  "status": "connected"
}
```

Response 503:

```json
{
  "status": 503,
  "title": "Database unavailable"
}
```

The response does not expose connection strings or exception details.

## Authentication DTOs

### POST `/api/auth/register/customer`

Request:

```json
{
  "fullName": "string",
  "email": "string",
  "password": "string"
}
```

Response 201:

```json
{
  "id": "guid",
  "fullName": "string",
  "email": "string",
  "roles": ["Customer"],
  "accessToken": "jwt",
  "expiresAt": "2026-12-06T12:00:00+00:00"
}
```

Passwords are never returned or logged.

### POST `/api/auth/register/provider`

Request:

```json
{
  "fullName": "string",
  "email": "string",
  "password": "string",
  "city": "string",
  "state": "string",
  "country": "string",
  "bio": "string|null",
  "locality": "string|null",
  "postalCode": "string|null"
}
```

Required:

- `fullName`: max 100
- `email`: valid, max 256
- `password`: required, max 128
- `city`, `state`, `country`: required, max 200
- `bio`: optional, max 2000
- `locality`: optional, max 200
- `postalCode`: optional, max 32

Provider registration creates a Provider role and a `Pending` ProviderProfile.
It does not create a separate Customer role.

### POST `/api/auth/login`

Request:

```json
{
  "email": "string",
  "password": "string"
}
```

Response 200: same shape as registration:

```json
{
  "id": "guid",
  "fullName": "string",
  "email": "string",
  "roles": ["Customer", "Provider", "Admin"],
  "accessToken": "jwt",
  "expiresAt": "2026-12-06T12:00:00+00:00"
}
```

Unknown email and incorrect password return the same 401 response.
Identity lockout behavior can apply after repeated failures.

## Provider profile

### GET `/api/providers/me`

Provider role required.
Response:

```json
{
  "fullName": "string",
  "email": "string",
  "bio": "string|null",
  "locality": "string|null",
  "city": "string|null",
  "state": "string|null",
  "country": "string|null",
  "postalCode": "string|null",
  "verificationStatus": "Pending|Approved|Rejected|MoreInformationRequired"
}
```

### PUT `/api/providers/me`

Request:

```json
{
  "bio": "string|null",
  "locality": "string|null",
  "city": "string|null",
  "state": "string|null",
  "country": "string|null",
  "postalCode": "string|null"
}
```

All six fields are represented in a full update.
Empty strings become null.
Validation: Bio 1000, locality 100, city/state/country 100, postal code 20.
The endpoint cannot modify verification fields.

## Provider services

### GET `/api/providers/me/services`

Provider role required.

Response:

```json
[
  {
    "serviceId": "guid",
    "serviceName": "string",
    "categoryId": "guid",
    "categoryName": "string",
    "experienceYears": 0,
    "startingPrice": 100.50,
    "isActive": true
  }
]
```

Inactive historical associations are included.

### PUT `/api/providers/me/services`

Bare JSON array:

```json
[
  {
    "serviceId": "guid",
    "experienceYears": 3,
    "startingPrice": 100.50
  }
]
```

- Maximum 50 entries.
- Duplicate service IDs are rejected.
- `experienceYears`: 0–80.
- `startingPrice`: null or a non-negative decimal fitting decimal(10,2).
- Services and categories must exist and be active.
- Empty array soft-deactivates all existing associations.
- Re-added previously inactive associations are reactivated.

## Provider service areas

### GET `/api/providers/me/service-areas`

Response:

```json
[
  {
    "locality": "string|null",
    "city": "string",
    "state": "string",
    "country": "string",
    "postalCode": "string|null"
  }
]
```

### PUT `/api/providers/me/service-areas`

Bare JSON array:

```json
[
  {
    "locality": "string|null",
    "city": "string",
    "state": "string",
    "country": "string",
    "postalCode": "string|null"
  }
]
```

- Maximum 20 entries.
- City, state and country are required.
- Length limits: 200 for locality/city/state/country and 32 for postal code.
- Duplicate entries are rejected case-insensitively after trimming.
- Empty array removes all areas.
- Matched existing entries retain ID and `CreatedAt`; removed entries are deleted.

## Provider availability

### GET `/api/providers/me/availability`

Response:

```json
[
  {
    "dayOfWeek": "Monday",
    "startTime": "09:00:00",
    "endTime": "17:00:00"
  }
]
```

### PUT `/api/providers/me/availability`

Bare JSON array:

```json
[
  {
    "dayOfWeek": "Monday",
    "startTime": "09:00:00",
    "endTime": "17:00:00"
  }
]
```

- Maximum 20 intervals.
- Day names: Sunday–Saturday.
- `startTime` and `endTime` are required local wall-clock `TimeOnly` values.
- End time must be later than start time.
- Overlaps on the same day are rejected; adjacent intervals are allowed.
- Empty array clears availability.

## Provider verification

### POST `/api/providers/me/verification/resubmit`

Provider role required.
Allowed only in `MoreInformationRequired`.
No request body.

Response:

```json
{
  "providerId": "guid",
  "verificationStatus": "Pending",
  "verificationRemarks": null,
  "reviewedBy": null,
  "reviewedAt": null,
  "updatedAt": "2026-12-06T12:00:00+00:00"
}
```

### GET `/api/admin/provider-verifications`

Admin role required.

Query:

- `status`: optional; defaults to `Pending`
- Values: `Pending`, `Approved`, `Rejected`, `MoreInformationRequired`

Response is an array of:

```json
{
  "providerId": "guid",
  "fullName": "string",
  "email": "string",
  "verificationStatus": "Pending",
  "verificationRemarks": "string|null",
  "reviewedBy": "guid|null",
  "reviewedAt": "2026-12-06T12:00:00+00:00",
  "createdAt": "2026-12-06T12:00:00+00:00",
  "updatedAt": "2026-12-06T12:00:00+00:00"
}
```

### GET `/api/admin/provider-verifications/{providerId}`

Admin role required.

Response:

```json
{
  "providerId": "guid",
  "fullName": "string",
  "email": "string",
  "bio": "string|null",
  "locality": "string|null",
  "city": "string|null",
  "state": "string|null",
  "country": "string|null",
  "postalCode": "string|null",
  "verificationStatus": "Pending",
  "verificationRemarks": "string|null",
  "reviewedBy": "guid|null",
  "reviewedAt": "2026-12-06T12:00:00+00:00",
  "createdAt": "2026-12-06T12:00:00+00:00",
  "updatedAt": "2026-12-06T12:00:00+00:00"
}
```

### PUT `/api/admin/provider-verifications/{providerId}`

Admin role required.

Request:

```json
{
  "status": "Approved|Rejected|MoreInformationRequired",
  "remarks": "string|null"
}
```

- Remarks are required for `Rejected` and `MoreInformationRequired`.
- Remarks are optional for `Approved`.
- Remarks are max 2000.
- `Pending` is not accepted as an admin decision.
- Approved/rejected providers cannot be processed again and return 409.
- The provider with `MoreInformationRequired` can resubmit.

The response has the same shape as the admin verification detail.

## Public service catalog

### GET `/api/services`

Anonymous.

Response:

```json
[
  {
    "id": "guid",
    "name": "string",
    "description": "string|null",
    "services": [
      {
        "id": "guid",
        "name": "string",
        "description": "string|null"
      }
    ]
  }
]
```

Only active categories and active services are returned.

## Public provider discovery

### GET `/api/providers`

Anonymous.

Query parameters:

- `serviceId`: optional GUID
- `categoryId`: optional GUID
- `city`: optional string
- `state`: optional string
- `country`: optional string
- `postalCode`: optional string
- `dayOfWeek`: optional
- `page`: optional, default 1
- `pageSize`: optional, default 20, maximum 50

At least one of `serviceId`, `categoryId`, or `city` is required.
If both `serviceId` and `categoryId` are supplied, `serviceId` takes precedence.
Location filters match `ProviderServiceAreas`, not the ProviderProfile's residential/location fields.
`dayOfWeek` matches provider availability and is not timezone-dependent.

Response:

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "items": [
    {
      "providerId": "guid",
      "fullName": "string",
      "bio": "string|null",
      "location": {
        "locality": "string|null",
        "city": "string",
        "state": "string",
        "country": "string",
        "postalCode": "string|null"
      },
      "services": [
        {
          "serviceId": "guid",
          "name": "string",
          "categoryId": "guid",
          "categoryName": "string",
          "experienceYears": 3,
          "startingPrice": 100.50
        }
      ],
      "serviceAreas": [
        {
          "locality": "string|null",
          "city": "string",
          "state": "string",
          "country": "string",
          "postalCode": "string|null"
        }
      ]
    }
  ]
}
```

Only Approved providers with active provider-service associations and active catalog services/categories are returned.
The list uses deterministic price/name/UserId sorting.
AI ranking is not implemented.

### GET `/api/providers/{providerId}`

Anonymous.

Response adds availability intervals:

```json
{
  "providerId": "guid",
  "fullName": "string",
  "bio": "string|null",
  "location": {
    "locality": "string|null",
    "city": "string",
    "state": "string",
    "country": "string",
    "postalCode": "string|null"
  },
  "services": [],
  "serviceAreas": [],
  "availability": [
    {
      "dayOfWeek": "Monday",
      "startTime": "09:00:00",
      "endTime": "17:00:00"
    }
  ]
}
```

Not found 404 unless the provider is Approved and has an active provider-service association.

Discovery responses do not expose email, phone, verification remarks, reviewer information or coordinates.

## Service requests

### POST `/api/service-requests`

Customer role required.

Request:

```json
{
  "originalDescription": "string",
  "categoryId": "guid|null",
  "serviceId": "guid|null",
  "problemDescription": "string|null",
  "urgency": "Low|Medium|High|Emergency|null",
  "preferredDate": "2026-12-10",
  "preferredStartTime": "09:00:00",
  "preferredEndTime": "10:00:00",
  "timeZoneId": "string",
  "locality": "string|null",
  "city": "string",
  "state": "string",
  "country": "string",
  "postalCode": "string|null",
  "latitude": 12.34,
  "longitude": 77.56
}
```

Rules:

- Original description: required, max 2000.
- Problem description: optional, max 2000.
- City/state/country: required, max 200.
- Locality max 200; postal code max 32.
- Timezone ID is required and must resolve through `TimeZoneInfo`.
- Preferred date cannot be before today in the supplied timezone.
- End time must be later than start time.
- Latitude: -90 to 90; longitude: -180 to 180.
- At least one of category or service is required.
- If service and category are both supplied, the category must match the service.
- Catalog category/service must be active.
- Status is set to `Open`.
- Customer ID and timestamps are server-set.

Response 201:

```json
{
  "id": "guid",
  "originalDescription": "string",
  "categoryId": "guid|null",
  "categoryName": "string|null",
  "serviceId": "guid|null",
  "serviceName": "string|null",
  "problemDescription": "string|null",
  "urgency": "Low|Medium|High|Emergency|null",
  "preferredDate": "2026-12-10",
  "preferredStartTime": "09:00:00",
  "preferredEndTime": "10:00:00",
  "timeZoneId": "string",
  "locality": "string|null",
  "city": "string",
  "state": "string",
  "country": "string",
  "postalCode": "string|null",
  "latitude": 12.34,
  "longitude": 77.56,
  "status": "Open|Completed|Cancelled",
  "createdAt": "2026-12-06T12:00:00+00:00",
  "updatedAt": "2026-12-06T12:00:00+00:00"
}
```

No Location header is set.

### GET `/api/service-requests/me`

Customer role required.
Returns the authenticated customer's requests, newest first.
Response is an array of `ServiceRequestResponse`.
An empty array is returned when no requests exist.

## Bookings

### POST `/api/service-requests/{requestId}/bookings`

Customer role required.

Request:

```json
{
  "providerId": "guid"
}
```

Rules:

- ServiceRequest must exist, belong to the customer, and be Open.
- Provider must be Approved.
- Provider must offer the requested active service/category.
- Provider service area must match the request location.
- Provider availability must cover the complete preferred time range on the preferred weekday.
- One Pending or Accepted booking per ServiceRequest is enforced.
- Booking status starts as `Pending`.

### GET `/api/bookings/me`

Customer role required.
Returns an array of `BookingResponse`, newest first.

### GET `/api/providers/me/bookings`

Provider role required.
Returns an array of `BookingResponse`, newest first.

### PUT `/api/providers/me/bookings/{bookingId}/accept`

Provider role required.
Only Pending -> Accepted is valid.
Sets `ProviderResponseAt` and `UpdatedAt`.

### PUT `/api/providers/me/bookings/{bookingId}/reject`

Provider role required.
Only Pending -> Rejected is valid.
Sets `ProviderResponseAt` and `UpdatedAt`.

### PUT `/api/providers/me/bookings/{bookingId}/complete`

Provider role required.
Only Accepted -> Completed is valid.
Sets `CompletedAt`, `UpdatedAt`, and atomically sets the associated `ServiceRequest.Status` to `Completed`.

### PUT `/api/bookings/{bookingId}/cancel`

Customer or Provider role required.

Request:

```json
{
  "reason": "string|null"
}
```

- Reason max 1000 characters.
- The actor must own the booking as the customer or provider.
- Only Pending or Accepted bookings can be cancelled.
- Cancellation actor is derived from ownership.
- Sets status, actor, reason, `CancelledAt` and `UpdatedAt`.

Booking response:

```json
{
  "id": "guid",
  "serviceRequestId": "guid",
  "providerId": "guid",
  "status": "Pending|Accepted|Rejected|Cancelled|Completed",
  "providerResponseAt": "2026-12-06T12:00:00+00:00",
  "cancellationActor": "Customer|Provider|Admin|null",
  "cancellationReason": "string|null",
  "cancelledAt": "2026-12-06T12:00:00+00:00",
  "completedAt": "2026-12-06T12:00:00+00:00",
  "createdAt": "2026-12-06T12:00:00+00:00",
  "updatedAt": "2026-12-06T12:00:00+00:00",
  "serviceRequest": {
    "id": "guid",
    "originalDescription": "string",
    "categoryId": "guid|null",
    "categoryName": "string|null",
    "serviceId": "guid|null",
    "serviceName": "string|null",
    "status": "Open|Completed|Cancelled",
    "preferredDate": "2026-12-10",
    "preferredStartTime": "09:00:00",
    "preferredEndTime": "10:00:00",
    "timeZoneId": "string",
    "locality": "string|null",
    "city": "string",
    "state": "string",
    "country": "string",
    "postalCode": "string|null"
  }
}
```

## Reviews

### POST `/api/bookings/{bookingId}/review`

Customer role required.

Request:

```json
{
  "rating": 5,
  "comment": "string|null"
}
```

- Booking must belong to the authenticated customer.
- Booking status must be `Completed`.
- Rating, when present, must be 1–5.
- Comment max 2000; empty strings become null.
- At least one of rating or comment is required.
- Only one review per booking.

Response 201:

```json
{
  "id": "guid",
  "bookingId": "guid",
  "rating": 5,
  "comment": "string|null",
  "createdAt": "2026-12-06T12:00:00+00:00",
  "updatedAt": "2026-12-06T12:00:00+00:00"
}
```

No Location header is set.

### GET `/api/providers/{providerId}/reviews`

Anonymous.

Query:

- `page`: default 1
- `pageSize`: default 20, maximum 50

Response:

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "items": [
    {
      "id": "guid",
      "bookingId": "guid",
      "rating": 5,
      "comment": "string|null",
      "createdAt": "2026-12-06T12:00:00+00:00",
      "updatedAt": "2026-12-06T12:00:00+00:00"
    }
  ]
}
```

Customer identity and AI-analysis data are not exposed.

## Notifications

### GET `/api/notifications/me`

Any authenticated role.

Query:

- `page`: default 1
- `pageSize`: default 20, maximum 50

Response:

```json
{
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "items": [
    {
      "id": "guid",
      "type": "ReviewSubmitted",
      "title": "string",
      "message": "string",
      "relatedEntityType": "string|null",
      "relatedEntityId": "guid|null",
      "isRead": false,
      "createdAt": "2026-12-06T12:00:00+00:00",
      "readAt": "2026-12-06T12:00:00+00:00"
    }
  ]
}
```

Only the authenticated user's notifications are returned, newest first.

### PUT `/api/notifications/{notificationId}/read`

Any authenticated role.
No request body.

Response is `NotificationResponse`.
Already-read notifications keep their original `ReadAt`.
Notifications belonging to another user or missing return 404.

### PUT `/api/notifications/me/read-all`

Any authenticated role.
No request body.

Response:

```json
{
  "updatedCount": 3
}
```

Only unread notifications for the authenticated user are changed.

## Notification types

The implemented NotificationType values are:

- `NewBookingRequest`
- `BookingAccepted`
- `BookingRejected`
- `BookingCancelledByCustomer`
- `BookingCancelledByProvider`
- `BookingCompleted`
- `ReviewSubmitted`
- `ReviewUpdated`
- `ProviderVerificationApproved`
- `ProviderVerificationRejected`
- `ProviderVerificationRequested`
- `ProviderVerificationResubmitted`

Related entity notifications retain history; no notification deletion workflow is implemented.

## Workflow notes

- A provider can have Customer and Provider roles.
- Provider and customer booking cancellation ownership is checked against both identities and corresponding roles.
- An accepted booking blocks another active attempt for the ServiceRequest; rejected/cancelled/completed attempts do not remain active.
- Booking completion changes both the Booking status and nested ServiceRequest status to Completed.
- Rejected is final for provider verification v1.
- Admin verification decisions require remarks for Rejected and MoreInformationRequired.
- New provider registrations and resubmissions notify all Admin users.
- Provider and review state changes create provider/customer notifications where implemented.

## Missing or uncertain configuration

- CORS is not configured.
- No Angular API development proxy is configured.
- No public provider-profile name has a separate entity field; discovery reads the Identity name claim.
- AI review analysis endpoints are not implemented.
- Review editing is not implemented.
- ServiceRequest cancel/edit endpoints are not implemented.
- ServiceRequest status cancellation behavior is not implemented outside completion.
- Admin user assignment/role-management endpoints are not implemented.
- No refresh-token endpoint is implemented.
- No `.http` live-test file or Swagger UI package is defined; OpenAPI is built in and mapped in development.
