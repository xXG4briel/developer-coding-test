# HackerNews Best Stories API

API RESTful em ASP.NET Core que retorna as N melhores histórias do Hacker News ordenadas por score, com cache e proteção contra sobrecarga do HN.

## Como rodar

**Com Docker (recomendado):**

```bash
docker compose up --build
curl "http://localhost:8080/api/beststories?n=10"
```

**Localmente:**

```bash
cd developer-coding-test
dotnet run --project HackerNews.Api
curl "http://localhost:5000/api/beststories?n=10"
```

**Testes unitários:**

```bash
# localmente
cd developer-coding-test && dotnet test

# via Docker (sem precisar do .NET instalado)
docker compose --profile test run --rm tests
```

## Contrato da API

```
GET /api/beststories?n={count}
```

| Parâmetro | Comportamento |
|---|---|
| `n <= 0` | 400 Bad Request |
| `n > 500` | 400 Bad Request (cap documentado) |
| `n > total disponível` | retorna o que existir, sem erro |

Resposta:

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

## Decisões técnicas

### Cache no serviço, não no cliente HTTP

O resultado já processado — itens mapeados para `StoryResponse` e ordenados por score — é o que entra no `IMemoryCache`, não as respostas JSON cruas do Firebase. Isso significa que qualquer valor de `n` compartilha a mesma entrada de cache: uma única busca serve chamadas com `n=5`, `n=10` e `n=200` ao mesmo tempo.

TTL padrão de 5 minutos, configurável via `HackerNews__CacheTtlSeconds`.

### Proteção contra cache stampede

Quando o cache expira e chegam 50 requisições ao mesmo tempo, sem proteção todas elas disparariam 50 chamadas ao HN. A solução usa `SemaphoreSlim(1, 1)` com double-checked locking:

1. Checa o cache (sem lock) — retorna imediatamente se houver hit.
2. Adquire o semáforo.
3. Checa o cache de novo — pode ser que outro goroutine já tenha populado enquanto esperávamos.
4. Só então busca do HN, popula o cache e libera o semáforo.

Resultado: uma rajada de N requisições simultâneas num miss dispara exatamente **uma** recarga.

`SemaphoreSlim` foi preferido a `Lazy<Task>` por ser mais legível e deixar o padrão explícito para quem revisar.

### Concorrência limitada na busca dos itens

O endpoint `beststories.json` retorna ~200 IDs. Buscar cada item sequencialmente seria lento; buscar todos de uma vez poderia sobrecarregar o HN e estourar connection pools.

`Parallel.ForEachAsync` com `MaxDegreeOfParallelism` configurável (padrão: 10) resolve isso: corre várias buscas em paralelo mas mantém pressão controlada. O token de cancelamento é propagado até cada chamada HTTP individual.

### A ordem do `beststories.json` não é confiável

O endpoint retorna IDs, não histórias. A documentação do HN não garante que esses IDs estão ordenados por score. Por isso, buscamos os detalhes de todos os itens e ordenamos pelo campo `score` real — não pela posição no array original.

### Typed HttpClient + Polly

`IHttpClientFactory` gerencia o ciclo de vida dos `HttpClient` e evita o problema clássico de socket exhaustion. `AddStandardResilienceHandler()` do pacote `Microsoft.Extensions.Http.Resilience` adiciona retry com backoff exponencial, timeout e circuit breaker com configurações sensatas por padrão — sem precisar escrever pipeline Polly manualmente.

### Mapeamento null-safe

Jobs e polls do HN frequentemente não têm `url` nem `descendants`. O mapeamento trata isso explicitamente: `uri` recebe `null` (não lança exceção), `commentCount` recebe `0`. `time` é epoch em segundos — convertido com `DateTimeOffset.FromUnixTimeSeconds` e serializado como ISO 8601 com offset (`+00:00`).

### Warm-up do cache na inicialização

A primeira requisição em um cache frio seria lenta — precisaria buscar ~200 IDs e depois os detalhes de cada item antes de responder. Para eliminar esse custo para o usuário, um `BackgroundService` (`CacheWarmupService`) é iniciado junto com a aplicação e pré-aquece o cache com `MaxN` itens imediatamente.

Se o HN estiver indisponível na inicialização, o warm-up falha silenciosamente (apenas um log de warning) e a aplicação continua funcionando — o primeiro chamador real absorve o custo do cold start nesse caso de borda.

### Cap de 500 em `n`

Sem um teto, um cold start com `n=10000` tentaria buscar 10 mil itens do HN de uma vez. O limite de 500 é documentado na resposta de erro e configurável via `HackerNews__MaxN`, deixando claro para o chamador que é uma restrição intencional, não um bug.

---

## Sobre o processo de desenvolvimento

Este projeto foi desenvolvido com assistência do **Claude Sonnet 4.6** (Anthropic) como par de programação via [Claude Code](https://claude.ai/code). O LLM foi usado para acelerar o scaffolding, discutir trade-offs arquiteturais e revisar decisões — todas as escolhas técnicas descritas acima foram deliberadas e validadas durante o processo.
