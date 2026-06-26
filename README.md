# HackerNews Best Stories API

A RESTful API built with ASP.NET Core that returns the top N Hacker News stories ordered by score, with caching and protection against HN overload.

## How to run

**With Docker (recommended):**

```bash
docker compose up --build
curl "http://localhost:8080/api/beststories?n=10"
```

**Locally:**

```bash
cd developer-coding-test
dotnet run --project HackerNews.Api
curl "http://localhost:5000/api/beststories?n=10"
```

**Unit tests:**

```bash
# locally
cd developer-coding-test && dotnet test

# via Docker (no .NET installation required)
docker compose --profile test run --rm tests
```

## API Contract

```
GET /api/beststories?n={count}
```

| Parameter | Behavior |
|---|---|
| `n <= 0` | 400 Bad Request |
| `n > 500` | 400 Bad Request (documented cap) |
| `n > total available` | returns whatever exists, no error |

Response:

```json
[
  {
    "title": "string",
    "uri": "string | null",
    "postedBy": "string",
    "time": "2019-10-12T13:43:01.0000000+00:00",
    "score": 1337,
    "commentCount": 42
  }
]
```

---

## Technical decisions

### Cache at the service layer, not the HTTP client

The already-processed result — items mapped to `StoryResponse` and sorted by score — is what goes into `IMemoryCache`, not the raw Firebase JSON responses. This means any value of `n` shares the same cache entry: a single fetch serves calls with `n=5`, `n=10`, and `n=200` simultaneously.

Default TTL is 5 minutes, configurable via `HackerNews__CacheTtlSeconds`.

### Cache stampede protection

When the cache expires and 50 requests arrive simultaneously, without protection all of them would trigger 50 calls to HN. The solution uses `SemaphoreSlim(1, 1)` with double-checked locking:

1. Check the cache (lock-free) — return immediately on a hit.
2. Acquire the semaphore.
3. Check the cache again — another thread may have populated it while we were waiting.
4. Only then fetch from HN, populate the cache, and release the semaphore.

Result: a burst of N simultaneous requests on a miss triggers exactly **one** reload.

`SemaphoreSlim` was preferred over `Lazy<Task>` for being more readable and making the pattern explicit for reviewers.

### Bounded concurrency when fetching items

The `beststories.json` endpoint returns ~200 IDs. Fetching each item sequentially would be slow; fetching all at once could overload HN and exhaust connection pools.

`Parallel.ForEachAsync` with a configurable `MaxDegreeOfParallelism` (default: 10) solves this: multiple fetches run in parallel while keeping the load controlled. The cancellation token is propagated to each individual HTTP call.

### The order of `beststories.json` is not reliable

The endpoint returns IDs, not stories. HN's documentation does not guarantee those IDs are sorted by score. Therefore, we fetch the details of all items and sort by the actual `score` field — not by their position in the original array.

### Typed HttpClient + Polly

`IHttpClientFactory` manages the `HttpClient` lifecycle and avoids the classic socket exhaustion problem. `AddStandardResilienceHandler()` from the `Microsoft.Extensions.Http.Resilience` package adds retry with exponential backoff, timeout, and circuit breaker with sensible defaults — no need to write a Polly pipeline manually.

### Null-safe mapping

HN jobs and polls frequently have no `url` or `descendants`. The mapping handles this explicitly: `uri` receives `null` (no exception thrown), `commentCount` receives `0`. `time` is epoch in seconds — converted with `DateTimeOffset.FromUnixTimeSeconds` and serialized as ISO 8601 with offset (`+00:00`).

### Cache warm-up on startup

The first request on a cold cache would be slow — it would need to fetch ~200 IDs and then the details of each item before responding. To eliminate that cost for the user, a `BackgroundService` (`CacheWarmupService`) starts alongside the application and pre-warms the cache with `MaxN` items immediately.

If HN is unavailable at startup, the warm-up fails silently (just a warning log) and the application continues working — the first real caller absorbs the cold-start cost in that edge case.

### Cap of 500 on `n`

Without a ceiling, a cold start with `n=10000` would try to fetch 10,000 items from HN at once. The limit of 500 is documented in the error response and configurable via `HackerNews__MaxN`, making it clear to the caller that this is an intentional restriction, not a bug.

---

## About the development process

This project was developed with assistance from **Claude Sonnet 4.6** (Anthropic) as a pair-programming tool via [Claude Code](https://claude.ai/code). The LLM was used to accelerate scaffolding, discuss architectural trade-offs, and review decisions — all technical choices described above were deliberately made and validated throughout the process.
