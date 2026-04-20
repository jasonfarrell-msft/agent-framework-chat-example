#!/usr/bin/env sh
set -e

if [ -z "$AZURE_RESOURCE_GROUP" ] || [ -z "$API_NAME" ] || [ -z "$WEB_URL" ]; then
  echo "Skipping CORS wiring (azd outputs not yet populated)."
  exit 0
fi

echo "Allowing CORS origin '$WEB_URL' on Container App '$API_NAME'..."
az containerapp ingress cors update \
    --name "$API_NAME" \
    --resource-group "$AZURE_RESOURCE_GROUP" \
    --allowed-origins "$WEB_URL" \
    --allowed-methods GET POST OPTIONS \
    --allowed-headers '*' \
    --max-age 3600 > /dev/null

echo "Done."
