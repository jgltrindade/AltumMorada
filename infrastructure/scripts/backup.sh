#!/usr/bin/env bash
# Backup completo do Altum Morada: banco (mysqldump consistente) + arquivos (volume de storage) + manifesto com hashes.
# Uso: infrastructure/scripts/backup.sh [pasta-de-destino] [--keep N]
#   pasta-de-destino  padrão: <repositório>/backups (não versionada)
#   --keep N          mantém só os N backups mais recentes nessa pasta (sem a opção, nada é apagado)
# Variáveis: ALTUM_COMPOSE_FILE, ALTUM_ENV_FILE, ALTUM_PROJECT (ver _common.sh). Detalhes: docs/deployment.md §6.
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/_common.sh"

DEST="$REPO_DIR/backups"; KEEP=""
while [ $# -gt 0 ]; do
  case "$1" in
    --keep) KEEP="${2:?informe a quantidade}"; shift 2 ;;
    -h|--help) sed -n '2,6p' "$0"; exit 0 ;;
    *) DEST="$1"; shift ;;
  esac
done
case "$KEEP" in '') ;; *[!0-9]*|0) fail "--keep exige um número maior que zero" ;; esac

umask 077 # o backup contém dados pessoais: só o dono lê
STAMP="$(date -u '+%Y%m%d-%H%M%S')"
OUT="$DEST/altum-backup-$STAMP"
mkdir -p "$OUT"
trap 'stop_helper; dc exec -T mysql rm -f /tmp/altum-db.sql.gz >/dev/null 2>&1 || true' EXIT

[ -n "$(container_of mysql)" ] || fail "o serviço mysql não está em execução (docker compose up -d mysql)"
wait_healthy mysql 60

log "Lendo versão do schema e contagens…"
SCHEMA="$(mysql_query 'SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC LIMIT 1')"
COUNTS="$(table_counts)"

# 1) Banco primeiro (snapshot transacional); depois os arquivos: todo arquivo citado no dump já existe no storage.
log "Exportando o banco…"
dc exec -T mysql bash -c 'set -euo pipefail
  MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction --quick --routines --triggers --events \
    --set-gtid-purged=OFF --no-tablespaces --hex-blob --default-character-set=utf8mb4 "$MYSQL_DATABASE" \
    | gzip -6 > /tmp/altum-db.sql.gz'
docker cp "$(container_of mysql):/tmp/altum-db.sql.gz" "$(host_path "$OUT/db.sql.gz")" >/dev/null
dc exec -T mysql rm -f /tmp/altum-db.sql.gz

log "Compactando os arquivos (storage)…"
start_helper
docker exec "$HELPER" tar czf /tmp/storage.tar.gz -C /data/storage .
docker cp "$HELPER:/tmp/storage.tar.gz" "$(host_path "$OUT/storage.tar.gz")" >/dev/null
stop_helper

APP_VERSION="$(grep -E '^APP_VERSION=' "$ENV_FILE" 2>/dev/null | tail -n 1 | cut -d= -f2-)"
{
  printf '{\n  "format": 1,\n  "createdAt": "%s",\n' "$(date -u '+%Y-%m-%dT%H:%M:%SZ')"
  printf '  "appVersion": "%s",\n  "schemaVersion": "%s",\n' "${APP_VERSION:-local}" "$SCHEMA"
  printf '  "files": {\n'
  printf '    "db.sql.gz": { "sha256": "%s", "bytes": %s },\n' "$(sha256_of "$OUT/db.sql.gz")" "$(size_of "$OUT/db.sql.gz")"
  printf '    "storage.tar.gz": { "sha256": "%s", "bytes": %s }\n  },\n' "$(sha256_of "$OUT/storage.tar.gz")" "$(size_of "$OUT/storage.tar.gz")"
  printf '  "counts": {'
  first=1
  while IFS='=' read -r table count; do
    [ -z "$table" ] && continue
    [ $first -eq 1 ] && first=0 || printf ','
    printf '\n    "%s": %s' "$table" "$count"
  done <<< "$COUNTS"
  printf '\n  }\n}\n'
} > "$OUT/manifest.json"

log "Backup concluído: $OUT"
log "Schema: $SCHEMA"

if [ -n "$KEEP" ]; then
  # Nomes com data UTC ordenam cronologicamente; apaga só pastas no padrão altum-backup-*.
  ls -1d "$DEST"/altum-backup-* 2>/dev/null | sort -r | tail -n +"$((KEEP + 1))" | while read -r old; do
    log "Removendo backup antigo: $old"; rm -rf -- "$old"
  done
fi
log "Lembrete: copie a pasta para fora do servidor (NAS, disco externo)."
