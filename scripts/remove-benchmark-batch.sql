DO $$
BEGIN
    IF current_setting('benchmark.batch_id', true) IS NULL
       OR btrim(current_setting('benchmark.batch_id', true)) = '' THEN
        RAISE EXCEPTION
            'Set benchmark.batch_id in this session before running batch cleanup';
    END IF;

    IF current_setting('benchmark.batch_id') !~ '^[A-Za-z0-9_-]+$' THEN
        RAISE EXCEPTION
            'benchmark.batch_id may contain only letters, numbers, _ and -';
    END IF;
END $$;

DELETE FROM users
WHERE "Email" LIKE 'bench-' ||
    current_setting('benchmark.batch_id') ||
    '-%@benchmark.invalid';
