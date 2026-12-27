#!/bin/bash

API_URL="http://localhost:5001/api/orders"

count=${1:-10000}
if [[ ! $count =~ ^[1-9][0-9]*$ ]]; then
  echo "Usage: bash benchmark.sh [positive-order-count]" >&2
  exit 2
fi
command -v uuidgen >/dev/null || { echo "uuidgen is required" >&2; exit 1; }

echo "=== Order Processing Benchmark ==="
echo "Sending $count orders to API..."
echo ""

for ((i=1; i<=count; i++)); do
    curl -fsS -o /dev/null -X POST "$API_URL" \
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
    if (( i % 20 == 0 )); then wait; fi
done

wait

echo ""
echo "=== All requests sent! ==="
echo "Watch worker logs with: docker logs -f order-worker"
echo ""
echo "Or check RabbitMQ UI: http://localhost:15672 (guest/guest)"
