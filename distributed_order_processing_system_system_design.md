# Distributed Order Processing System (DOPS)

## 1. Problem Statement
Design a **highly available, scalable, and fault-tolerant distributed order processing system** similar to what is used in large e‑commerce platforms (Amazon/Flipkart).

The system should handle:
- Order creation
- Payment processing
- Inventory reservation
- Order fulfillment
- Order status tracking

Target scale:
- Millions of users
- Tens of thousands of orders per minute
- Multi-region readiness

---

## 2. Functional Requirements

### Core
- Create an order
- Validate inventory
- Reserve inventory
- Process payment
- Confirm or cancel order
- Track order status

### Secondary
- Order history
- Retry failed steps
- Partial failure handling
- Notifications (email/SMS/push)

---

## 3. Non‑Functional Requirements

- **Availability:** 99.99%
- **Scalability:** Horizontal scaling
- **Consistency:** Eventual consistency (strong where needed)
- **Latency:** < 200 ms for order placement (excluding async steps)
- **Fault tolerance:** No single point of failure
- **Idempotency:** Safe retries

---

## 4. High‑Level Architecture

```
Client
  |
API Gateway
  |
Order Service  ---> Kafka / Event Bus <--- Inventory Service
  |                    |               Payment Service
  |                    |
Order DB          Notification Service
```

### Key Pattern: **Event‑Driven + Saga Pattern**

---

## 5. Core Services

### 5.1 API Gateway
- Authentication & authorization
- Rate limiting
- Request routing
- Idempotency key enforcement

Tech: AWS API Gateway / NGINX / Envoy

---

### 5.2 Order Service

**Responsibilities:**
- Create order
- Maintain order state machine
- Orchestrate saga

**Order States:**
```
CREATED → PAYMENT_PENDING → INVENTORY_RESERVED → CONFIRMED
                     ↘ FAILED / CANCELLED
```

**Database:**
- PostgreSQL / Aurora
- Orders table is source of truth

---

### 5.3 Inventory Service

**Responsibilities:**
- Check availability
- Reserve stock
- Release stock on failure

**Techniques:**
- Optimistic locking
- Redis for fast stock reads

---

### 5.4 Payment Service

**Responsibilities:**
- Initiate payment
- Handle async callbacks
- Emit success/failure events

**Key Concept:**
- Payments are **never rolled back**, only compensated

---

### 5.5 Notification Service

- Consumes order events
- Sends email/SMS/push

Fully async and retryable

---

## 6. Saga Pattern (Orchestration)

**Why Saga?**
- Distributed transactions without 2PC

**Flow:**
1. Order created
2. Inventory reserved
3. Payment processed
4. Order confirmed

**Compensation:**
- Payment fails → release inventory
- Inventory fails → cancel order

---

## 7. Event Bus

- Kafka / AWS SNS+SQS
- Topic examples:
  - order.created
  - inventory.reserved
  - payment.failed

Benefits:
- Loose coupling
- Retry & replay

---

## 8. Database Design (Simplified)

### Orders
- order_id (PK)
- user_id
- status
- total_amount
- created_at

### Order_Items
- order_id (FK)
- product_id
- quantity

---

## 9. Idempotency Strategy

- Client sends **Idempotency‑Key**
- Stored in Redis with request hash
- Prevents duplicate orders on retries

---

## 10. Failure Scenarios

| Failure | Handling |
|------|---------|
Payment timeout | Retry async |
Inventory conflict | Compensation |
Service down | Circuit breaker |
Duplicate request | Idempotency |

---

## 11. Scaling Strategy

- Stateless services → Auto Scaling
- Partition Kafka by order_id
- Database sharding by user_id

---

## 12. Observability

- Centralized logging (ELK)
- Distributed tracing (OpenTelemetry)
- Metrics (Prometheus + Grafana)

---

## 13. Security

- OAuth/JWT
- PII encryption
- PCI compliance for payments

---

## 14. Tech Stack (Example)

- Backend: .NET Core Microservices
- Frontend: React
- Messaging: Kafka
- DB: PostgreSQL + Redis
- Cloud: AWS

---

## 15. Interview Talking Points (FAANG‑Style)

- Why Saga over 2PC
- How to ensure idempotency
- Handling partial failures
- Eventual consistency trade‑offs

---

## 16. Hands-on Implementation Plan (Option B)

We will build this system incrementally like a real production project.

### Phase 1: Foundation (Day 1–2)
- Define service boundaries
- Define API contracts
- Define event schemas
- Local dev setup with Docker

### Phase 2: Order Service (Day 3–5)
- ASP.NET Core Web API
- Order state machine
- PostgreSQL integration
- Idempotency handling

### Phase 3: Inventory Service (Day 6–7)
- Stock reservation logic
- Optimistic locking
- Redis cache

### Phase 4: Payment Service (Day 8–9)
- Mock payment gateway
- Async callbacks
- Compensation logic

### Phase 5: Event Bus + Saga (Day 10–12)
- Kafka / AWS SQS
- Saga orchestration
- Retry & DLQ

### Phase 6: Observability & Resilience (Day 13–14)
- Logging & tracing
- Circuit breakers
- Load testing

---

## 17. Phase 1 – Service Boundaries

### Services
- Order Service (Orchestrator)
- Inventory Service
- Payment Service
- Notification Service

Each service:
- Owns its database
- Communicates via events

---

## 18. Phase 1 – API Contracts

### Create Order
```
POST /orders
Headers:
Idempotency-Key: <uuid>

Request:
{
  "userId": "u123",
  "items": [
    { "productId": "p1", "quantity": 2 }
  ]
}
```

Response:
```
202 Accepted
{
  "orderId": "o123",
  "status": "CREATED"
}
```

---

## 19. Phase 1 – Events

### order.created
```
{
  "orderId": "o123",
  "items": [...],
  "timestamp": "..."
}
```

### inventory.reserved
```
{
  "orderId": "o123",
  "success": true
}
```

### payment.completed
```
{
  "orderId": "o123",
  "status": "SUCCESS"
}
```

---

## 20. Local Dev Stack

- Docker Compose
- PostgreSQL
- Redis
- Kafka (or LocalStack for AWS)

---

## 21. Repository Structure

```
/order-system
  /order-service
  /inventory-service
  /payment-service
  /notification-service
  /docker-compose.yml
```

---

## 22. Resume-Ready Impact

- Event-driven microservices
- Saga-based distributed transactions
- Idempotent APIs
- AWS-ready architecture

Next: **Emit `order.created` event from Order Service**


---

## 23. Emitting `order.created` Event (Order Service)

### Why
- Decouple Order Service from Inventory & Payment
- Enable async processing
- Foundation for Saga orchestration

---

### Event Contract: `order.created`
```json
{
  "eventId": "uuid",
  "eventType": "order.created",
  "orderId": "uuid",
  "userId": "u123",
  "items": [
    { "productId": "p1", "quantity": 2 }
  ],
  "timestamp": "2026-01-14T10:00:00Z"
}
```

---

### Event Publisher Abstraction
```csharp
public interface IEventPublisher
{
    Task PublishAsync<T>(string topic, T message);
}
```

---

### Kafka Publisher (Simplified)
```csharp
public class KafkaEventPublisher : IEventPublisher
{
    public Task PublishAsync<T>(string topic, T message)
    {
        // Serialize + publish to Kafka
        Console.WriteLine($"Event published to {topic}");
        return Task.CompletedTask;
    }
}
```

---

### OrderCreated Event Model
```csharp
public record OrderCreatedEvent(
    Guid EventId,
    Guid OrderId,
    string UserId,
    List<OrderItemDto> Items,
    DateTime Timestamp
);
```

---

### Emit Event After Order Creation
```csharp
var orderCreatedEvent = new OrderCreatedEvent(
    Guid.NewGuid(),
    order.Id,
    request.UserId,
    request.Items,
    DateTime.UtcNow
);

await _eventPublisher.PublishAsync(
    "order.created",
    orderCreatedEvent
);
```

📌 **Important Rule**: Event is published **after DB commit** to avoid phantom orders.

---

### Failure Handling
- If event publish fails → retry via background worker
- Use Outbox pattern in production

---

### Interview Talking Points
- Why async events over sync REST
- At-least-once delivery
- Event schema versioning

---

Next: **Inventory Service consumes `order.created`**

