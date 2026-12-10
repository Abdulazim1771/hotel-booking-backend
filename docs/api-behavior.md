# Reservations API behavior

All errors use [problem details](https://www.rfc-editor.org/rfc/rfc9457) (`application/problem+json`). A `400` lists field errors under `errors`, keyed by camelCase field name. A `409` carries a machine-readable `code` extension so the frontend can tell conflicts apart.

| Status | Meaning |
| --- | --- |
| `400` | Invalid input; `errors` names the fields |
| `401` | No valid session; sign in |
| `403` | Signed in, but the role cannot use this endpoint |
| `404` | The resource does not exist or is not visible to this user |
| `409` | Price, capacity, idempotency, or cancellation-policy conflict; see `code` |

## Health and contract

`GET /health/live` checks whether the API process is responding. In Development, `GET /openapi/v1.json` returns the generated contract.

## Availability

`GET /api/availability` requires `checkIn`, `checkOut`, and `guests`. Send calendar dates as `yyyy-MM-dd` and the guest count as a positive integer. Check-in can start today in the hotel's configured time zone. Checkout must follow check-in and fall within the booking window, which defaults to 180 days from today. Invalid searches return `400` with field errors. Availability is public.

The response contains `checkIn`, `checkOut`, `guests`, `nights`, `currency`, and `rooms`. Each room type that fits the party and has inventory records for the entire stay includes `roomTypeId`, `name`, `maxGuests`, `isAvailable`, and `total`. The total sums nightly rates through the night before checkout. `isAvailable` is false if any of those nights is sold out. An empty `rooms` array means no room type fits the party and dates.

## Sessions

These routes return `501 Not Implemented` until their use case is added. The contract below is agreed with the frontend.

Sign-in uses an email and password and issues a session cookie. The cookie is `HttpOnly`, `Secure` outside Development, and `SameSite=Strict`, and expires after 8 hours without use. The API enables no CORS policy, so it serves the React app from the same origin (the Vite dev server proxies `/api`). Together these prevent cross-site requests from carrying the session, so writes need no separate CSRF token. Unauthenticated API calls get `401` rather than a redirect.

| Method | Route | Behavior |
| --- | --- | --- |
| `GET` | `/api/auth/session` | `200` with the current session, or `401` when signed out |
| `POST` | `/api/auth/sign-in` | Body `{ "email", "password" }`. `200` with the session and a cookie, or `401` for an unknown email or wrong password (the response does not say which) |
| `POST` | `/api/auth/sign-out` | Clears the cookie and returns `204`, whether or not a session existed |

A session is `{ "name": "Alex Guest", "email": "guest@example.com", "role": "guest" }`. `role` is `guest` or `staff`. Guest registration is not offered yet; accounts are created in the database.

## Guest bookings

These routes return `501 Not Implemented` until their use case is added. The contract below is agreed with the frontend.

Booking routes require the `guest` role. A guest sees and changes only their own bookings; another guest's reference returns `404`. A booking is:

```json
{
  "reference": "HB-1001",
  "roomTypeId": "deluxe",
  "roomName": "Deluxe",
  "checkIn": "2027-01-14",
  "checkOut": "2027-01-16",
  "guests": 2,
  "nights": 2,
  "total": 330.00,
  "currency": "USD",
  "status": "Confirmed"
}
```

`status` is `Confirmed` or `Cancelled`. `total` is the price agreed at confirmation and never changes afterward.

| Method | Route | Behavior |
| --- | --- | --- |
| `POST` | `/api/bookings` | Confirm a pay-at-hotel booking; `201` with the booking |
| `GET` | `/api/bookings` | The guest's bookings, newest check-in first |
| `GET` | `/api/bookings/{reference}` | One of the guest's bookings |
| `POST` | `/api/bookings/{reference}/cancel` | Cancel one of the guest's bookings; `200` with the booking |

### Confirming

`POST /api/bookings` takes `{ "roomTypeId", "checkIn", "checkOut", "guests", "expectedTotal" }` and requires an `Idempotency-Key` header of 1–100 characters. `expectedTotal` is the stay total the guest reviewed. The stay dates follow the availability rules, and `guests` must not exceed the room type's `maxGuests`.

In one PostgreSQL transaction, Reservations locks the inventory rows for every night of the stay in date order, checks that each night has a room left, sums the current nightly rates, and compares the sum with `expectedTotal`. If everything matches, it reserves one room on every night and stores the booking with that total. Otherwise nothing changes and the API returns `409`:

| `code` | When | Extra fields |
| --- | --- | --- |
| `sold_out` | Any night has no room left, or the stay has no inventory | — |
| `price_changed` | The current total differs from `expectedTotal` | `total`, `currency` |
| `idempotency_key_reused` | The key was already used for different booking details | — |

Retrying with the same key and the same details returns the original booking with `201`, even if prices or capacity changed since. Keys are scoped to the signed-in guest. Use a new key when the guest changes what they are booking.

### Cancelling

A guest can cancel a confirmed booking until the start of check-in day in the hotel's time zone. Cancelling releases one room on every night of the stay in the same transaction as the status change. After the cutoff the API returns `409` with code `cancellation_closed`. Cancelling an already cancelled booking returns it unchanged with `200`.

## Staff

These routes return `501 Not Implemented` until their use case is added. The contract below is agreed with the frontend.

Staff routes require the `staff` role; a guest session gets `403`.

| Method | Route | Behavior |
| --- | --- | --- |
| `GET` | `/api/staff/arrivals?date=yyyy-MM-dd` | Confirmed bookings that check in on `date`. `date` is required |
| `GET` | `/api/staff/rates` | One rate per room type |
| `PUT` | `/api/staff/rates/{roomTypeId}` | Body `{ "nightlyRate" }`. Sets the rate and returns the updated rate; `404` for an unknown room type |

An arrival is `{ "reference", "guestName", "roomTypeId", "roomName", "guests", "checkIn", "checkOut" }`, ordered by guest name.

A rate is `{ "roomTypeId", "name", "nightlyRate", "currency" }`. The listed rate is the one for today in the hotel's time zone. An update sets that rate on every inventory night from today to the end of the booking window. `nightlyRate` must be greater than 0 with at most two decimal places. Earlier nights and confirmed booking totals are not changed. Rates per date range are a later extension.
