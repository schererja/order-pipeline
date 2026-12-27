# Order Processing System

A simplified event-driven order processing system built with ASP.NET Core, .NET Worker Service, and RabbitMQ, demonstrating asynchronous communication, background processing, and containerized deployment using Docker.

## Project Overview

This project models a real-world distributed system where order creation and order processing are decoupled using a message broker.

Instead of processing orders synchronously within the API, the system publishes an event to RabbitMQ. A background worker service consumes the event and processes the order asynchronously.

This architecture improves:

- **Responsiveness** - API returns immediately after publishing
- **Scalability** - Worker can scale independently
- **Fault isolation** - Processing failures don't block the API
- **Service decoupling** - No direct dependencies between services

## Architecture

### Components

1. **Order API (Producer)**
   - ASP.NET Core Web API
   - Accepts HTTP requests to create orders
   - Publishes OrderCreated events to RabbitMQ
   - Returns immediately (non-blocking)

2. **RabbitMQ (Message Broker)**
   - Durable queue configuration
   - Decouples producer from consumer
   - Supports reliable message delivery

3. **Order Worker (Consumer)**
   - .NET Worker Service (BackgroundService)
   - Subscribes to the queue
   - Processes messages asynchronously
   - Implements retry handling
   - Acknowledges messages after successful processing

## Project Structure

```
order-processing-system/
├── src/
│   ├── Order.Api/          # ASP.NET Core Web API (Producer)
│   ├── Order.Worker/       # Background Worker (Consumer)
│   ├── Order.Contracts/    # Shared event models
├── docker-compose.yml
├── README.md
```

## Technologies Used

- .NET 11 (SDK 11.0.101 or later 11.0 feature band)
- ASP.NET Core Web API
- .NET Worker Service
- RabbitMQ
- Docker

## Running the Project

### Option 1: Using Docker (Recommended)

```bash
docker compose up --build
```

RabbitMQ 4.4 uses a new volume named `rabbitmq-data-v4`. The old RabbitMQ 3 volume remains untouched. Existing messages and settings are not copied. To roll back, stop the new stack and restore the previous Compose file and application versions.

For local load testing, run `bash benchmark.sh 20` with curl and uuidgen installed. Omitting the count sends 10,000 orders in batches of 20.

Services:

- API: <http://localhost:5001>
- RabbitMQ Management UI: <http://localhost:15672>
  - Username: guest
  - Password: guest

### Option 2: Run Locally Without Docker

1. Start RabbitMQ locally
2. Run Order.Api: `dotnet run --project src/Order.Api -- --urls http://localhost:5001`
3. Run Order.Worker: `dotnet run --project src/Order.Worker`

## API Usage

### Create Order

```bash
curl -X POST http://localhost:5001/api/orders \
  -H "Content-Type: application/json" \
  -d '{
    "customerId": "123e4567-e89b-12d3-a456-426614174000",
    "customerName": "John Doe",
    "items": [
      {
        "productId": "223e4567-e89b-12d3-a456-426614174001",
        "productName": "Widget A",
        "quantity": 2,
        "unitPrice": 9.99
      }
    ]
  }'
```

## Building

```bash
dotnet build -c Release
dotnet test -c Release
```

## Design Decisions

- A single API project instead of full Clean Architecture to reduce unnecessary complexity.
- The async consumer acknowledges successful deliveries and requeues failures. Persistent failures can retry indefinitely.
- Shared contracts library for event schema consistency.

The focus is on clarity, correctness, and architectural understanding rather than over-engineering.
