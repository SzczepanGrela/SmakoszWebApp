#!/usr/bin/env bash
# Exercise the exact candidate images with an isolated, disposable database.
set -euo pipefail
cd "$(dirname "$0")/../.."
: "${SMAKOSZ_API_IMAGE:?Set the API image}" "${SMAKOSZ_ORCHESTRATOR_IMAGE:?Set the orchestrator image}"
export SMAKOSZ_CLIENT_IMAGE=unused:local SMAKOSZ_ALLOWED_HOSTS=localhost SMAKOSZ_BASE_URL=https://localhost
export SMAKOSZ_PUBLIC_ACCOUNTS_ENABLED=false SMAKOSZ_SMTP_PASSWORD='' SMAKOSZ_READ_ONLY_HOST=''
export SMAKOSZ_PUBLIC_TURNSTILE_SECRET_KEY='' SMAKOSZ_TURNSTILE_SECRET_KEY='' SMAKOSZ_PUBLIC_TURNSTILE_SITE_KEY=''
SMAKOSZ_DB_PASSWORD="$(openssl rand -hex 24)"
SMAKOSZ_HEALTH_KEY="$(openssl rand -hex 24)"
SMAKOSZ_CODE_HASHER_SECRET="$(openssl rand -hex 32)"
SMAKOSZ_JWT_PRIVATE_KEY="$(openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 2>/dev/null)"
SMAKOSZ_JWT_PUBLIC_KEY="$(openssl pkey -pubout <<<"$SMAKOSZ_JWT_PRIVATE_KEY")"
export SMAKOSZ_DB_PASSWORD SMAKOSZ_HEALTH_KEY SMAKOSZ_CODE_HASHER_SECRET SMAKOSZ_JWT_PRIVATE_KEY SMAKOSZ_JWT_PUBLIC_KEY

project="smakosz-check-$(openssl rand -hex 8)"
stack() {
  docker compose -p "$project" --env-file /dev/null -f docker-compose.coolify.yml -f - "$@" \
    <<<'networks: {default: {internal: true}}'
}
trap 'stack down -v --timeout 5' EXIT
stack up -d --wait --wait-timeout 120 api orchestrator
for service in api orchestrator; do
  stack exec -T "$service" sh -ec '
    test "$(id -u)" != 0
    grep -Eq "^CapEff:[[:space:]]+0+$" /proc/1/status
    grep -Eq "^NoNewPrivs:[[:space:]]+1$" /proc/1/status
    grep -q " / [^ ]* ro," /proc/mounts
    grep -q " /tmp tmpfs " /proc/mounts
    test ! -S /var/run/docker.sock
    test "$Features__MlEnabled" = false
    curl -fsS http://localhost:8080/health/live >/dev/null
  '
  test "$(docker inspect -f '{{.HostConfig.PidsLimit}}' "$(stack ps -q "$service")")" = 256
done
stack exec -T postgres psql -U smakosz -Atc 'SELECT count(*) FROM hangfire.server' | grep -Eq '^[1-9][0-9]*$'
# No key contents or names go into CI logs.
keys() {
  stack exec -T api sh -ec 'cd "$HOME/.aspnet/DataProtection-Keys"; ls key-*.xml'
}
before="$(keys)"
stack up -d --no-deps --force-recreate --wait --wait-timeout 100 api
test "$before" = "$(keys)"
echo "API, orchestrator, background worker and registration key persistence passed."
