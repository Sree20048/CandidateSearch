SELECT set_config(
    'benchmark.row_count',
    COALESCE(NULLIF(current_setting('benchmark.row_count', true), ''), '1000'),
    false
);
SELECT set_config(
    'benchmark.tenant_id',
    COALESCE(NULLIF(current_setting('benchmark.tenant_id', true), ''), '1'),
    false
);
SELECT set_config(
    'benchmark.batch_id',
    COALESCE(
        NULLIF(current_setting('benchmark.batch_id', true), ''),
        md5(random()::text || clock_timestamp()::text)
    ),
    false
);
SELECT set_config(
    'benchmark.location_mode',
    COALESCE(NULLIF(current_setting('benchmark.location_mode', true), ''), 'varied'),
    false
);
SELECT set_config(
    'benchmark.location_value',
    COALESCE(NULLIF(current_setting('benchmark.location_value', true), ''), 'Kochi'),
    false
);


-- 2. Validate parameters
DO $$
DECLARE
    setting_name text;
    row_count_value text;
BEGIN
    FOREACH setting_name IN ARRAY ARRAY[
        'benchmark.row_count',
        'benchmark.tenant_id',
        'benchmark.batch_id',
        'benchmark.location_mode',
        'benchmark.location_value'
    ]
    LOOP
        IF current_setting(setting_name, true) IS NULL
           OR btrim(current_setting(setting_name, true)) = '' THEN
            RAISE EXCEPTION 'Missing required session parameter: %',
                setting_name;
        END IF;
    END LOOP;

    row_count_value := current_setting('benchmark.row_count');

    IF row_count_value !~ '^[0-9]+$'
       OR row_count_value::numeric NOT BETWEEN 1 AND 10000000 THEN
        RAISE EXCEPTION
            'benchmark.row_count must be between 1 and 10000000';
    END IF;

    IF current_setting('benchmark.tenant_id') !~ '^[1-9][0-9]*$' THEN
        RAISE EXCEPTION 'Invalid benchmark.tenant_id';
    END IF;

    IF current_setting('benchmark.batch_id') !~ '^[A-Za-z0-9_-]+$' THEN
        RAISE EXCEPTION 'benchmark.batch_id may contain only letters, numbers, _ and -';
    END IF;

    IF current_setting('benchmark.location_mode')
       NOT IN ('varied', 'fixed') THEN
        RAISE EXCEPTION
            'benchmark.location_mode must be varied or fixed';
    END IF;
END $$;


-- Re-running in the same SQL session refreshes only this batch.
DELETE FROM users
WHERE "Email" LIKE 'bench-' ||
    current_setting('benchmark.batch_id') ||
    '-%@benchmark.invalid';


-- Insert benchmark data
WITH params AS MATERIALIZED (
    SELECT
        current_setting('benchmark.row_count')::integer AS row_count,
        current_setting('benchmark.tenant_id')::integer AS tenant_id,
        current_setting('benchmark.batch_id') AS batch_id,
        current_setting('benchmark.location_mode') AS location_mode,
        current_setting('benchmark.location_value') AS location_value
),
seed AS MATERIALIZED (
    SELECT
        sequence_number,
        gen_random_uuid() AS user_id,
        'bench-' || params.batch_id || '-' ||
            sequence_number || '@benchmark.invalid' AS email,
        params.tenant_id,
        params.location_mode,
        params.location_value
    FROM params
    CROSS JOIN LATERAL
        generate_series(1, params.row_count) AS generated(sequence_number)
),
inserted_users AS (
    INSERT INTO users (
        "Id",
        "TenantId",
        "Email",
        "PasswordHash",
        created_at
    )
    SELECT
        seed.user_id,
        seed.tenant_id,
        seed.email,
        'benchmark-only-invalid-password-hash',
        NOW()
    FROM seed
    RETURNING "Id", "TenantId", "Email"
)
INSERT INTO candidates (
    "Id",
    "UserId",
    "TenantId",
    "Name",
    "DateOfBirth",
    "Gender",
    "Location",
    "Education",
    created_at,
    last_login_at
)
SELECT
    gen_random_uuid(),
    inserted_users."Id",
    inserted_users."TenantId",
    'Candidate ' || seed.sequence_number,
    DATE '1960-01-01' +
        (seed.sequence_number % 18000)::integer,
    (ARRAY['Female', 'Male', 'Other'])
        [(seed.sequence_number % 3)::integer + 1],
    CASE
        WHEN seed.location_mode = 'fixed'
            THEN seed.location_value
        ELSE
            (ARRAY['Kochi', 'Chennai', 'Bengaluru', 'Mumbai'])
                [(seed.sequence_number % 4)::integer + 1]
    END,
    (ARRAY['B.Tech', 'M.Tech', 'MBA', 'MCA', 'PhD'])
        [(seed.sequence_number % 5)::integer + 1],
    NOW() - make_interval(
        days => (seed.sequence_number % 3650)::integer
    ),
    CASE
        WHEN seed.sequence_number % 5 = 0 THEN NULL
        ELSE NOW() - make_interval(
            days => (seed.sequence_number % 900)::integer
        )
    END
FROM inserted_users
JOIN seed
    ON seed.email = inserted_users."Email";
