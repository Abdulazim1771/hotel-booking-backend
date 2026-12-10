-- Development accounts only. The passwords are public sample values: guest-password and staff-password.
INSERT INTO users (id, email, name, role, password_hash)
VALUES
    ('00000000-0000-0000-0000-000000000001', 'guest@example.com', 'Alex Guest', 'guest', 'PBKDF2-SHA256$100000$aYtxnlQ0VHDJryv75b60ig==$k8LNZWHLVok+CU2uj6KlC5q4OITZ2/gkyP+OnXKoPEk='),
    ('00000000-0000-0000-0000-000000000002', 'sam@example.com', 'Sam Chen', 'guest', 'PBKDF2-SHA256$100000$luZLFETPPE+aUVC9drCAgg==$yfEdX6CU6CiWFAXTP/9Cok3SjAm73758UQe6h0aVXVs='),
    ('00000000-0000-0000-0000-000000000003', 'staff@example.com', 'Riley Staff', 'staff', 'PBKDF2-SHA256$100000$OOIma/nrLvnSGuofMagNxQ==$yX320oyRLE18ZF2wu/mNSan5g65WD67QJ9IuT1oBLcA=')
ON CONFLICT (email) DO NOTHING;
