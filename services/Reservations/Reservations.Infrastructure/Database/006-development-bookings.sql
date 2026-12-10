-- Development bookings only. Re-running this script adds nothing twice.
WITH seed (user_email, idempotency_key, room_type_id, check_in_offset, nights, guests) AS (
    VALUES
        ('sam@example.com', 'seed-1', 'standard', 7, 2, 2),
        ('sam@example.com', 'seed-2', 'deluxe', 7, 3, 3),
        ('guest@example.com', 'seed-3', 'deluxe', 14, 2, 2)
),
inserted AS (
    INSERT INTO bookings (id, reference, user_id, room_type_id, check_in, check_out, guests, total, currency, status, idempotency_key)
    SELECT gen_random_uuid(), 'HB-' || nextval('booking_reference_seq'), u.id, s.room_type_id,
           CURRENT_DATE + s.check_in_offset, CURRENT_DATE + s.check_in_offset + s.nights, s.guests,
           (SELECT sum(n.nightly_rate) FROM nightly_inventory n
            WHERE n.room_type_id = s.room_type_id
              AND n.stay_date >= CURRENT_DATE + s.check_in_offset
              AND n.stay_date < CURRENT_DATE + s.check_in_offset + s.nights),
           'USD', 'Confirmed', s.idempotency_key
    FROM seed s
    JOIN users u ON u.email = s.user_email
    WHERE NOT EXISTS (SELECT 1 FROM bookings b WHERE b.user_id = u.id AND b.idempotency_key = s.idempotency_key)
    RETURNING room_type_id, check_in, check_out
)
UPDATE nightly_inventory n
SET rooms_reserved = n.rooms_reserved + booked.rooms
FROM (
    SELECT i.room_type_id, d::date AS stay_date, count(*)::integer AS rooms
    FROM inserted i
    CROSS JOIN generate_series(i.check_in, i.check_out - 1, interval '1 day') AS d
    GROUP BY i.room_type_id, d::date
) AS booked
WHERE n.room_type_id = booked.room_type_id AND n.stay_date = booked.stay_date;
