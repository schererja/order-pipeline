# Repository Guidelines

## Project Structure

- `src/Order.Api/` accepts `POST /api/orders` and publishes order events to RabbitMQ.
- `src/Order.Contracts/` contains shared models and events. When changing an event, check both the publisher and consumer for compatibility.
- `src/Order.Worker/` consumes events and processes orders asynchronously.
- `tests/Order.Api.Tests/` and `tests/Order.Worker.Tests/` mirror the two services. Keep generated `bin/` and `obj/` changes out of commits.

## Build, Test, and Run

Run commands from the repository root. Use .NET SDK 11.0.101 or a newer 11.0 feature band as specified in `global.json`.

- `dotnet build OrderProcessingSystem.slnx` restores dependencies and builds all five projects.
- `dotnet test --solution OrderProcessingSystem.slnx` runs both test suites.
- `docker compose up --build` builds and starts RabbitMQ, the API, and the worker. The API listens at `http://localhost:5001`.
- `docker compose down` stops and removes the local containers.

Use `benchmark.sh` only for deliberate local load testing. Run `bash benchmark.sh 20` for 20 orders. The default is 10,000.

## C# Style and Naming

Use four spaces for indentation, file-scoped namespaces, and braces on separate lines. Use PascalCase for types and methods, camelCase for parameters and locals, and an underscore prefix for private fields such as `_publisherMock`. Prefix interfaces with `I`, as in `IMessagePublisher`.

## Testing Guidelines

Use xUnit v3 with Microsoft.Testing.Platform and Moq. Name test files after the class under test, such as `OrdersControllerTests.cs`. Follow the `Method_Scenario_ExpectedResult` pattern, for example `CreateOrder_WithEmptyItems_ShouldReturnBadRequest`.

Run `dotnet test --project tests/Order.Api.Tests` for focused API checks. Cover both the HTTP response and whether the controller publishes a message. The repository specifies no minimum coverage percentage.

## Commits and Pull Requests

Recent commits use short, lowercase subjects without a required prefix. Use a specific action such as `add worker retry tests`. In pull requests, summarize the behavior change, link relevant issues, and list the checks you ran. Flag changes to event payloads or RabbitMQ configuration.
