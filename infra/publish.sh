#!/usr/bin/env bash
# Builds the API and UI images and pushes them to the registry IMAGE_PREFIX starts with.
# Inputs: IMAGE_PREFIX (registry host and path, lowercase, e.g. ghcr.io/owner/repo), IMAGE_TAG,
# REGISTRY_USER and REGISTRY_TOKEN (push access to IMAGE_PREFIX).
set -euo pipefail
cd "$(dirname "$0")/.."
registry=${IMAGE_PREFIX%%/*}

# GHCR sometimes does not find a layer it has just stored
push() {
  for delay in 5 15 30; do
    docker push "$1" && return
    sleep "$delay"
  done
  docker push "$1"
}

docker build -f src/BudgetManager.Api/Dockerfile -t "$IMAGE_PREFIX/api:$IMAGE_TAG" -t "$IMAGE_PREFIX/api:latest" .
docker build -t "$IMAGE_PREFIX/ui:$IMAGE_TAG" -t "$IMAGE_PREFIX/ui:latest" src/BudgetManager.UI

printf '%s\n' "$REGISTRY_TOKEN" | docker login "$registry" -u "$REGISTRY_USER" --password-stdin
for image in api ui; do
  push "$IMAGE_PREFIX/$image:$IMAGE_TAG"
  push "$IMAGE_PREFIX/$image:latest"
done
docker logout "$registry"
