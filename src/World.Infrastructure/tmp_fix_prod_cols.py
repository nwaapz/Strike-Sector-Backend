import psycopg2

conn = psycopg2.connect(
    host="localhost",
    port=5432,
    dbname="strike_sector_world",
    user="STS",
    password="STS",
)
conn.autocommit = True
cur = conn.cursor()
cur.execute(
    """
    SELECT column_name
    FROM information_schema.columns
    WHERE table_name = 'ResourceDefinitions'
    ORDER BY ordinal_position
    """
)
print("columns:", [r[0] for r in cur.fetchall()])
cur.execute('SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY 1')
print("history:", [r[0] for r in cur.fetchall()])

cur.execute(
    """
    ALTER TABLE "ResourceDefinitions"
      ADD COLUMN IF NOT EXISTS "LastProductionAt" timestamp with time zone,
      ADD COLUMN IF NOT EXISTS "ProductionAmountPerTick" integer NOT NULL DEFAULT 1,
      ADD COLUMN IF NOT EXISTS "ProductionIntervalSeconds" integer NOT NULL DEFAULT 0
    """
)
print("altered")
cur.execute(
    """
    SELECT column_name
    FROM information_schema.columns
    WHERE table_name = 'ResourceDefinitions'
    ORDER BY ordinal_position
    """
)
print("columns after:", [r[0] for r in cur.fetchall()])
conn.close()
