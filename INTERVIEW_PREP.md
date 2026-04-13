# Interview Prep — Distributed Order Processing System

## 0. What Does My System Do?

This is a **Distributed Order Processing System** — a backend platform that handles the full lifecycle of an e-commerce order, from placement to confirmation or cancellation, built as a set of loosely coupled microservices.

### The Problem It Solves
In a real e-commerce platform (Amazon, Flipkart), placing an order isn't a single operation — it involves **multiple services** that must coordinate reliably: checking inventory, charging payment, and notifying the customer. If any step fails, the system must **undo previous steps gracefully** (compensation). This system solves that coordination problem at scale.

### What Happens When a User Places an Order
1. **Client** sends `POST /orders` with items and an `Idempotency-Key` header
2. **API Gateway** routes the request to the Order Service
3. **Order Service** validates the request, persists the order (status: `Created`), and publishes an `order.created` event
4. **Inventory Service** picks up the event, checks stock, reserves items, and publishes `inventory.reserved`
5. **Payment Service** picks up the reservation success, charges the customer via a payment gateway, and publishes `payment.completed`
6. **Order Saga Orchestrator** (inside Order Service) listens to both `inventory.reserved` and `payment.completed`, advancing the order through its state machine: `Created → PaymentPending → Confirmed`
7. **Notification Service** listens for `order.confirmed` or `order.cancelled` and notifies the user

If inventory is unavailable or payment fails, the saga triggers **compensating actions** — cancelling the order and releasing reserved stock — so the system never ends up in an inconsistent state.

### Key Capabilities
- **Order creation** with async processing (returns `202 Accepted`)
- **Inventory reservation** with optimistic locking
- **Payment processing** via a pluggable gateway (mock for demo, swappable to Stripe/PayPal)
- **Saga-based distributed transactions** — no 2PC, no global locks
- **Idempotent API** — safe retries via `Idempotency-Key` header
- **Event-driven communication** — services are decoupled via Kafka topics
- **Order status tracking** and **order history** per user
- **Automatic compensation** on partial failures
- **User notifications** on order confirmation/cancellation

### Tech Stack
- **Backend:** .NET 8 / ASP.NET Core Web API
- **Messaging:** Kafka (with in-memory bus for local dev)
- **Database:** PostgreSQL via EF Core (in-memory for local dev)
- **Architecture:** Event-driven microservices + Orchestration Saga
- **Infrastructure:** Docker Compose for local dev, AWS-ready

### Services at a Glance
| Service | Responsibility | Owns |
|---|---|---|
| **Order Service** | Order CRUD, saga orchestration, idempotency | Orders DB |
| **Inventory Service** | Stock check, reservation, release | Products DB |
| **Payment Service** | Charge customer, emit success/failure | Payments DB |
| **Notification Service** | Notify user on order outcomes | — (stateless) |
| **API Gateway** | Routing, rate limiting, auth | — |
| **SharedContracts** | Event schemas, messaging interfaces | — (shared library) |

---

## 1. Architecture & Design Decisions

### Q: Walk me through the high-level architecture.
**A:** It's an event-driven microservices system with 4 core services — **Order, Inventory, Payment, Notification** — communicating via an event bus (Kafka). An API Gateway sits in front for routing, rate limiting, and auth. Each service owns its database (Database-per-Service pattern), and we use the **Saga pattern (orchestration)** for distributed transaction coordination.

```
Client → API Gateway → Order Service → Event Bus ← Inventory Service
                                          ↕            Payment Service
                                   Notification Service
```

### Q: Why microservices instead of a monolith?
**A:**
- **Independent deployability** — Payment team can ship without blocking Inventory
- **Independent scaling** — Inventory reads are 10x more frequent than payment writes
- **Fault isolation** — Payment gateway outage doesn't take down order creation
- **Tech flexibility** — Each service can choose its own DB/cache strategy

### Q: Why event-driven over synchronous REST calls between services?
**A:**
- **Temporal decoupling** — Order Service doesn't block waiting for Inventory/Payment
- **Resilience** — If Payment Service is down, events queue up and process when it recovers
- **Replay** — Kafka retains events, enabling replay for debugging or new consumers
- **Loose coupling** — Services only know about event contracts, not each other's APIs

---

## 2. Saga Pattern

### Q: Why Saga over Two-Phase Commit (2PC)?
**A:**
- 2PC requires a **global lock** across all participants — kills throughput at scale
- 2PC has a **single coordinator SPOF** — if it crashes mid-commit, all participants are stuck
- Saga uses **local transactions + compensating actions** — each service commits independently
- Trade-off: Saga gives **eventual consistency** (acceptable here) vs. 2PC's strong consistency

### Q: Explain the Saga flow in your system.
**A:** Orchestration-based saga managed by `OrderSagaOrchestrator`:

1. **Order Service** creates order (status: `Created`) → publishes `order.created`
2. **Inventory Service** consumes event → reserves stock → publishes `inventory.reserved`
3. **Order Saga** consumes `inventory.reserved`:
   - Success → updates order to `PaymentPending`
   - Failure → cancels order, publishes `order.cancelled`
4. **Payment Service** consumes `inventory.reserved` (success only) → charges → publishes `payment.completed`
5. **Order Saga** consumes `payment.completed`:
   - Success → confirms order (`Confirmed`), publishes `order.confirmed`
   - Failure → fails order, publishes `order.cancelled` (compensation)
6. **Notification Service** consumes `order.confirmed` / `order.cancelled` → notifies user

### Q: What are the compensation actions?
**A:**
| Failure | Compensation |
|---|---|
| Inventory reservation fails | Order cancelled, no further steps |
| Payment fails | Order failed + `order.cancelled` published → Inventory releases stock |

### Q: Orchestration vs. Choreography — why orchestration?
**A:**
- **Orchestration** (what we use): Central `OrderSagaOrchestrator` controls the flow — easier to reason about, debug, and add steps
- **Choreography**: Each service reacts to events independently — simpler but harder to trace, can create cyclic dependencies
- We chose orchestration because the order flow is **sequential and well-defined** — the orchestrator makes the state machine explicit

---

## 3. Event-Driven Architecture

### Q: What are your event contracts?
**A:** All events are immutable records in `SharedContracts/Events/`:
```csharp
public record OrderCreatedEvent(Guid EventId, Guid OrderId, string UserId, List<OrderItemEvent> Items, DateTime Timestamp);
public record InventoryReservedEvent(Guid EventId, Guid OrderId, bool Success, string? Reason, DateTime Timestamp);
public record PaymentCompletedEvent(Guid EventId, Guid OrderId, string Status, string? Reason, DateTime Timestamp);
```
Each event has an `EventId` for deduplication and a `Timestamp` for ordering.

### Q: Why publish events AFTER the DB commit?
**A:** From `OrdersController.CreateOrder`:
```csharp
await _db.SaveChangesAsync();          // DB commit first
await _eventPublisher.PublishAsync(...); // Then publish
```
If we publish first and DB fails → **phantom event** (downstream processes a non-existent order). Publishing after commit means worst case is a **lost event** (order exists but event not sent) — fixable via the **Outbox Pattern** in production.

### Q: What is the Outbox Pattern and when would you use it?
**A:** Instead of publishing directly to Kafka, write the event to an `Outbox` table in the **same DB transaction** as the business data. A background worker polls the outbox and publishes to Kafka. This guarantees **atomicity** between state change and event publication. We'd add this for production to handle the publish-after-commit failure case.

### Q: How do you handle at-least-once delivery?
**A:** Kafka guarantees at-least-once. Consumers must be **idempotent** — processing the same event twice should produce the same result. The `EventId` on each event enables deduplication at the consumer level.

---

## 4. Idempotency

### Q: How does your idempotency work?
**A:** Client sends an `Idempotency-Key` header. The flow in `OrdersController`:
1. Check if key exists in store → return cached response if yes
2. Process the request normally
3. Save response against the key

```csharp
if (await _idempotency.ExistsAsync(idempotencyKey))
    return Ok(await _idempotency.GetResponseAsync<CreateOrderResponse>(idempotencyKey));
// ... process order ...
await _idempotency.SaveResponseAsync(idempotencyKey, response);
```

### Q: What's the race condition risk with your in-memory implementation?
**A:** Two concurrent requests with the same key could both pass the `ExistsAsync` check before either saves. In production, use **Redis with `SETNX`** (set-if-not-exists) for atomic check-and-set, or a DB unique constraint on the idempotency key.

### Q: Why is idempotency critical in distributed systems?
**A:**
- Network timeouts cause client retries — without idempotency, duplicate orders get created
- Event bus delivers at-least-once — consumers may process the same event multiple times
- Load balancers may retry on 5xx — backend may have already committed

---

## 5. Database Design & Consistency

### Q: Why Database-per-Service?
**A:**
- **Loose coupling** — services can evolve schemas independently
- **Independent scaling** — Inventory reads scale differently than Order writes
- **Fault isolation** — one DB going down doesn't cascade
- Trade-off: no cross-service JOINs, must use eventual consistency

### Q: What consistency model do you use?
**A:** **Eventual consistency** across services, **strong consistency** within each service (EF Core + PostgreSQL transactions). The order status progresses through a state machine: `Created → InventoryPending → PaymentPending → Confirmed/Cancelled/Failed`. At any point, the order's state is consistent within the Order Service DB.

### Q: How does optimistic locking work in Inventory Service?
**A:** The `Product.TryReserve` method checks stock before decrementing. EF Core's change tracking + `SaveChangesAsync` ensures the update is atomic within the DB. For high concurrency, we'd add a `RowVersion`/concurrency token so that if two requests try to reserve the last item, one gets a `DbUpdateConcurrencyException` and retries.

---

## 6. Failure Handling & Resilience

### Q: What happens if Payment Service is down?
**A:** The `inventory.reserved` event stays in Kafka. When Payment Service recovers, it consumes the backlog. The order remains in `PaymentPending` state. We could add a **timeout** — if payment isn't completed within X minutes, a scheduled job cancels the order and triggers compensation.

### Q: What about duplicate event processing?
**A:** Each event carries an `EventId`. Consumers can track processed event IDs (in DB or Redis) and skip duplicates. The saga orchestrator's state transitions are also naturally idempotent — confirming an already-confirmed order is a no-op.

### Q: How would you add circuit breakers?
**A:** Use **Polly** library in .NET:
- Wrap external calls (payment gateway) with circuit breaker policy
- After N consecutive failures → circuit opens → fast-fail for a cooldown period
- Half-open state tests if the dependency recovered

### Q: What's your DLQ (Dead Letter Queue) strategy?
**A:** Events that fail processing after N retries go to a DLQ topic (e.g., `order.created.dlq`). An alerting system monitors DLQ depth. Engineers can inspect, fix, and replay failed events.

---

## 7. Scaling & Performance

### Q: How would you handle 10K orders/minute?
**A:**
- **Kafka partitioning** by `orderId` — parallel consumers per partition
- **Stateless services** — horizontal auto-scaling behind a load balancer
- **Read replicas** for order status queries
- **Redis cache** for inventory stock levels (hot path)
- **Async processing** — order creation returns `202 Accepted` immediately

### Q: Why does CreateOrder return 202 instead of 200?
**A:** The order is created but not yet confirmed — inventory and payment happen asynchronously. `202 Accepted` signals "request received, processing in background." The client polls `GET /orders/{id}` for status updates.

### Q: How would you shard the Orders database?
**A:** Shard by `userId` — all orders for a user land on the same shard, enabling efficient order history queries. Cross-shard queries (admin dashboards) use a read-only aggregated view or CQRS pattern.

---

## 8. Observability

### Q: How would you trace a request across services?
**A:** **Distributed tracing** with OpenTelemetry:
- API Gateway generates a `correlationId` / `traceId`
- Propagated via Kafka message headers
- Each service logs with the traceId → searchable in centralized logging (ELK)
- Visualize the full saga flow in Jaeger/Zipkin

### Q: What metrics would you monitor?
**A:**
- Order creation rate & latency (p50, p95, p99)
- Saga completion rate & duration
- Payment success/failure ratio
- Kafka consumer lag per topic
- Inventory reservation failure rate
- DLQ depth

---

## 9. Security

### Q: How do you secure inter-service communication?
**A:**
- **API Gateway** handles external auth (JWT/OAuth)
- Internal services communicate via Kafka (network-level isolation)
- mTLS between services in production
- PII encryption at rest and in transit
- Payment data follows PCI compliance — tokenized, never stored raw

---

## 10. Code-Specific Deep Dives

### Q: Explain the Order state machine.
**A:** Defined in `OrderStatus` enum:
```
Created → PaymentPending → Confirmed
    ↘ Cancelled
         ↘ Failed
```
State transitions are enforced by domain methods (`MarkPaymentPending()`, `Confirm()`, `Cancel()`, `Fail()`) — invalid transitions throw exceptions, preventing inconsistent states.

### Q: Why use BackgroundService for consumers?
**A:** `BackgroundService` is .NET's built-in hosted service pattern. It runs alongside the web host, starts on app startup, and gracefully shuts down via `CancellationToken`. Each consumer (`InventoryEventConsumer`, `PaymentEventConsumer`, `OrderSagaOrchestrator`) subscribes to its topics in `ExecuteAsync`.

### Q: Why are event contracts in a SharedContracts project?
**A:** Single source of truth for event schemas. All services reference this project — ensures type safety and prevents schema drift. In a polyglot system, you'd use Protobuf/Avro schemas in a schema registry instead.

---

## 11. Production Readiness Gaps (What You'd Add)

| Gap | Solution |
|---|---|
| In-memory event bus | Replace with Kafka |
| In-memory idempotency | Redis with TTL |
| No outbox pattern | Outbox table + background publisher |
| No circuit breakers | Polly policies |
| No distributed tracing | OpenTelemetry + Jaeger |
| No retry/DLQ | Kafka retry topics + DLQ |
| No health checks | ASP.NET Health Checks middleware |
| EF Core InMemory DB | PostgreSQL + migrations |
| Mock payment gateway | Real gateway integration (Stripe) |

---

## 12. FAANG Behavioral Tie-Ins

- **"Tell me about a complex system you built"** → This system: event-driven microservices with saga orchestration
- **"How do you handle trade-offs?"** → Chose eventual consistency over strong consistency for throughput; orchestration over choreography for debuggability
- **"How do you ensure reliability?"** → Idempotency, compensation, at-least-once delivery, DLQ
- **"How would you scale this?"** → Kafka partitioning, stateless services, DB sharding, CQRS
