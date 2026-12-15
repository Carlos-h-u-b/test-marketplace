#!/bin/sh
# Backup diário: banco (pg_dump) + fotos originais, criptografados com restic.
# Agendado pelo cron (ver docs/implantacao.md). Roda a partir desta pasta.
set -eu
cd "$(dirname "$0")"

dc() { docker compose --profile ferramentas "$@"; }
restic() { dc run --rm -T backup "$@"; }

# Cria o repositório na primeira vez.
if ! restic cat config >/dev/null 2>&1; then
    restic init
fi

# Banco: dump direto para o restic, sem arquivo intermediário em disco.
dc exec -T postgres pg_dump -U velas_admin -d velas --format=custom \
    | restic backup --stdin --stdin-filename velas.dump --tag banco --quiet

# Fotos: só originais e metadados. As versões (tamanhos) são regeradas a partir dos originais.
restic backup /dados/fotos --exclude /dados/fotos/versoes --tag fotos --quiet

# Retenção: 7 diários, 4 semanais, 6 mensais.
restic forget --keep-daily 7 --keep-weekly 4 --keep-monthly 6 --prune --quiet

# Confere a integridade de uma parte dos dados a cada execução.
restic check --read-data-subset 5% --quiet

echo "backup ok: $(date -u +%Y-%m-%dT%H:%M:%SZ)"
