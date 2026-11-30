# World API

Postgres (`ConnectionStrings:World`) is the source of truth. Redis caches hot map and wallet reads.

```bash
docker compose up -d redis
```

Then run World.Api. It will not start if Redis is not reachable on `localhost:6379`.
