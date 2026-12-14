#!/bin/sh
# Executado pelo contêiner do PostgreSQL na primeira inicialização (docker compose, só desenvolvimento).
set -eu
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
    -v banco="$POSTGRES_DB" \
    -v senha_migrador="$VELAS_SENHA_MIGRADOR" \
    -v senha_app="$VELAS_SENHA_APP" \
    -f /papeis.sql
