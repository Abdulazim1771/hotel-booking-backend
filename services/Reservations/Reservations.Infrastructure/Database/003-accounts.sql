CREATE TABLE IF NOT EXISTS users (
    id uuid PRIMARY KEY,
    email text NOT NULL UNIQUE CHECK (email = lower(email)),
    name text NOT NULL,
    role text NOT NULL CHECK (role IN ('guest', 'staff')),
    password_hash text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now()
);
