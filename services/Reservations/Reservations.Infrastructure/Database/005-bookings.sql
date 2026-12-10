CREATE SEQUENCE IF NOT EXISTS booking_reference_seq START 1001;

CREATE TABLE IF NOT EXISTS bookings (
    id uuid PRIMARY KEY,
    reference text NOT NULL UNIQUE,
    user_id uuid NOT NULL REFERENCES users (id),
    room_type_id text NOT NULL REFERENCES room_types (id),
    check_in date NOT NULL,
    check_out date NOT NULL CHECK (check_out > check_in),
    guests integer NOT NULL CHECK (guests > 0),
    total numeric(10, 2) NOT NULL CHECK (total >= 0),
    currency char(3) NOT NULL,
    status text NOT NULL CHECK (status IN ('Confirmed', 'Cancelled')),
    idempotency_key text NOT NULL CHECK (length(idempotency_key) BETWEEN 1 AND 100),
    created_at timestamptz NOT NULL DEFAULT now(),
    cancelled_at timestamptz,
    UNIQUE (user_id, idempotency_key)
);

CREATE INDEX IF NOT EXISTS bookings_user_check_in ON bookings (user_id, check_in DESC);
CREATE INDEX IF NOT EXISTS bookings_confirmed_check_in ON bookings (check_in) WHERE status = 'Confirmed';
