#!/bin/sh
# Teste de restauração (mensal): restaura o último backup numa área temporária e confere
# que o banco abre e que as fotos estão lá. Não toca nos dados em produção.
set -eu
cd "$(dirname "$0")"

dc() { docker compose --profile ferramentas "$@"; }
restic() { dc run --rm -T backup "$@"; }
TESTE="velas-teste-restauracao-$$"

rm -rf restauracao && mkdir -p restauracao
trap 'docker rm -f "$TESTE" >/dev/null 2>&1 || true; rm -rf restauracao' EXIT

# 1. Fotos
restic restore latest --tag fotos --target /restauracao --quiet
FOTOS=$(find restauracao/dados/fotos/originais -type f -name '*.webp' | wc -l)
echo "fotos restauradas: $FOTOS"

# 2. Banco: num PostgreSQL descartável, sem rede.
restic dump latest --tag banco velas.dump > restauracao/velas.dump
docker run -d --name "$TESTE" --network none -e POSTGRES_PASSWORD=teste postgres:18-alpine >/dev/null
until docker exec "$TESTE" pg_isready -U postgres >/dev/null 2>&1; do sleep 1; done
docker exec "$TESTE" createdb -U postgres velas
docker exec -i "$TESTE" pg_restore -U postgres -d velas --no-owner --no-privileges --exit-on-error < restauracao/velas.dump
VELAS=$(docker exec "$TESTE" psql -U postgres -d velas -tAc 'SELECT count(*) FROM loja.velas')
REFERENCIADAS=$(docker exec "$TESTE" psql -U postgres -d velas -tAc 'SELECT count(*) FROM loja.imagens_vela')
echo "velas no banco restaurado: $VELAS; fotos usadas pelas velas: $REFERENCIADAS"

if [ "$REFERENCIADAS" -gt "$FOTOS" ]; then
    echo "ERRO: o banco aponta para mais fotos do que o backup tem." >&2
    exit 1
fi
echo "restauração ok: $(date -u +%Y-%m-%dT%H:%M:%SZ)"
