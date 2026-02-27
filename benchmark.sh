#!/bin/bash

API_URL="http://localhost:5001/api/orders"

echo "=== Order Processing Benchmark ==="
echo "Sending 10 orders to API..."
echo ""

for i in {1..10000}; do
  (
    curl -s -X POST "$API_URL" \
      -H "Content-Type: application/json" \
      -d "{
        \"customerId\": \"$(uuidgen)\",
        \"customerName\": \"Customer $i\",
        \"items\": [
          {
            \"productId\": \"$(uuidgen)\",
            \"productName\": \"Product $i\",
            \"quantity\": $((RANDOM % 5 + 1)),
            \"unitPrice\": $((RANDOM % 100 + 1)).99
          }
        ]
      }" &
  )
done

wait

echo ""
echo "=== All requests sent! ==="
echo "Watch worker logs with: docker logs -f order-worker"
echo ""
echo "Or check RabbitMQ UI: http://localhost:15672 (guest/guest)"
