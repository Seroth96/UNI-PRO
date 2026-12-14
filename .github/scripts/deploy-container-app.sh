#!/usr/bin/env bash
set -euo pipefail

image=$1
suffix=$2
environment=$3
target=(--name "$CONTAINER_APP" --resource-group "$RESOURCE_GROUP" --only-show-errors)

existing=$(az containerapp revision list "${target[@]}" --all \
  --query "[?name=='$CONTAINER_APP--$suffix'] | length(@)" --output tsv)
if [ "$existing" != "0" ]; then
  suffix="$suffix-r$GITHUB_RUN_NUMBER-$GITHUB_RUN_ATTEMPT"
fi
revision="$CONTAINER_APP--$suffix"

az containerapp update "${target[@]}" --image "$image" --revision-suffix "$suffix" \
  --set-env-vars "App__Environment=$environment" --output none

deadline=$((SECONDS + 600))
while true; do
  app_state=$(az containerapp show "${target[@]}" --query properties.provisioningState --output tsv || true)
  ready=$(az containerapp show "${target[@]}" --query properties.latestReadyRevisionName --output tsv || true)
  revision_state=$(az containerapp revision show "${target[@]}" --revision "$revision" \
    --query properties.provisioningState --output tsv || true)

  if [ "$app_state" = "Succeeded" ] && [ "$revision_state" = "Provisioned" ] && [ "$ready" = "$revision" ]; then
    break
  fi
  if [ "$app_state" = "Failed" ] || [ "$revision_state" = "Failed" ]; then
    echo "::error::Wdrożenie rewizji $suffix nie powiodło się. Szczegóły w logach rewizji w Azure."
    exit 1
  fi
  if [ "$SECONDS" -ge "$deadline" ]; then
    echo "::error::Rewizja $suffix nie stała się gotowa w 10 minut (aplikacja: $app_state, rewizja: $revision_state)."
    exit 1
  fi
  sleep 10
done

echo "Rewizja $suffix jest gotowa."
echo "suffix=$suffix" >> "$GITHUB_OUTPUT"
