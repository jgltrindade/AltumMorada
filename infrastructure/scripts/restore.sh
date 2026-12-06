#!/usr/bin/env bash
# Restaura um backup gerado por backup.sh: SUBSTITUI o banco e os arquivos do ambiente de destino.
# Uso: infrastructure/scripts/restore.sh <pasta-do-backup> [--yes]
#   --yes  não pede confirmação (uso em automação; cuidado)
# Variáveis: ALTUM_COMPOSE_FILE, ALTUM_ENV_FILE, ALTUM_PROJECT (ver _common.sh). Detalhes: docs/deployment.md §7.
set -euo pipefail
. "$(cd "$(dirname "$0")" && pwd)/_common.sh"

SRC=""; YES=0
while [ $# -gt 0 ]; do
  case "$1" in
    --yes) YES=1; shift ;;
    -h|--help) sed -n '2,5p' "$0"; exit 0 ;;
    *) SRC="$1"; shift ;;
  esac
done
[ -n "$SRC" ] || fail "informe a pasta do backup (ex.: backups/altum-backup-20261206-030000)"
SRC="$(cd "$SRC" && pwd)"
MANIFEST="$SRC/manifest.json"
[ -f "$MANIFEST" ] && [ -f "$SRC/db.sql.gz" ] && [ -f "$SRC/storage.tar.gz" ] || fail "pasta incompleta: manifest.json, db.sql.gz e storage.tar.gz são obrigatórios"

json_field() { grep -o "\"$1\": *\"[^\"]*\"" "$MANIFEST" | head -n 1 | sed 's/.*: *"\(.*\)"/\1/'; }
file_hash() { grep -o "\"$1\": *{ *\"sha256\": *\"[0-9a-f]*\"" "$MANIFEST" | sed 's/.*"\([0-9a-f]*\)"$/\1/'; }

# 1) Integridade antes de tocar em qualquer coisa.
log "Conferindo hashes…"
for f in db.sql.gz storage.tar.gz; do
  expected="$(file_hash "$f")"; actual="$(sha256_of "$SRC/$f")"
  [ -n "$expected" ] && [ "$expected" = "$actual" ] || fail "hash divergente em $f (arquivo corrompido ou alterado)"
done
gzip -t "$SRC/db.sql.gz" 2>/dev/null || fail "db.sql.gz não é um gzip válido"

TARGET="${ALTUM_PROJECT:-$(grep -E '^name:' "$COMPOSE_FILE" | head -n 1 | awk '{print $2}')}"
echo
echo "Backup:   $SRC"
echo "Criado:   $(json_field createdAt)   versão: $(json_field appVersion)   schema: $(json_field schemaVersion)"
echo "Destino:  projeto Docker \"$TARGET\" (env: $ENV_FILE)"
echo "ATENÇÃO: o banco e os arquivos atuais deste ambiente serão APAGADOS e substituídos pelo backup."
if [ "$YES" -ne 1 ]; then
  printf 'Digite o nome do projeto (%s) para confirmar: ' "$TARGET"
  read -r answer
  [ "$answer" = "$TARGET" ] || fail "confirmação não confere; nada foi alterado"
fi

trap 'stop_helper; dc exec -T mysql rm -f /tmp/altum-restore.sql.gz >/dev/null 2>&1 || true' EXIT

# 2) Para quem escreve; sobe só o banco.
log "Parando web e api…"
dc stop web api >/dev/null 2>&1 || true
dc up -d mysql >/dev/null
wait_healthy mysql 240

# 3) Banco: recria vazio e importa. As permissões do usuário da aplicação são por nome do banco e continuam válidas.
log "Restaurando o banco…"
docker cp "$(host_path "$SRC/db.sql.gz")" "$(container_of mysql):/tmp/altum-restore.sql.gz" >/dev/null
dc exec -T mysql bash -c 'set -euo pipefail
  export MYSQL_PWD="$MYSQL_ROOT_PASSWORD"
  mysql -uroot -e "DROP DATABASE IF EXISTS \`$MYSQL_DATABASE\`; CREATE DATABASE \`$MYSQL_DATABASE\` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;"
  gunzip -c /tmp/altum-restore.sql.gz | mysql -uroot --default-character-set=utf8mb4 "$MYSQL_DATABASE"
  rm -f /tmp/altum-restore.sql.gz'

# 4) Arquivos: esvazia o volume e extrai (dono = usuário da API).
log "Restaurando os arquivos…"
start_helper
docker cp "$(host_path "$SRC/storage.tar.gz")" "$HELPER:/tmp/storage.tar.gz" >/dev/null
docker exec "$HELPER" sh -c "set -e; find /data/storage -mindepth 1 -delete; tar xzf /tmp/storage.tar.gz -C /data/storage; chown -R $HELPER_IMAGE_UID:$HELPER_IMAGE_UID /data/storage"
stop_helper

# 5) Migrations mais novas (quando a aplicação é posterior ao backup) e subida.
log "Aplicando migrations pendentes…"
dc run --rm --no-deps api --migrate >/dev/null
log "Subindo api e web…"
dc up -d >/dev/null
wait_healthy api 240
wait_healthy web 120

# 6) Conferência: contagens atuais x manifesto (podem crescer só se houver migrations com dados novos).
log "Conferindo contagens…"
diverged=0
while IFS='=' read -r table count; do
  [ -z "$table" ] && continue
  expected="$(grep -o "\"$table\": *[0-9]*" "$MANIFEST" | head -n 1 | grep -o '[0-9]*$')"
  if [ "$expected" = "$count" ]; then printf '  %-20s %8s  ok\n' "$table" "$count"
  else printf '  %-20s %8s  esperado %s\n' "$table" "$count" "${expected:-?}"; diverged=1; fi
done <<< "$(table_counts)"
[ "$diverged" -eq 0 ] || fail "contagens divergentes após a restauração; verifique antes de liberar o uso"
log "Restauração concluída. Verifique o login e abra alguns documentos (docs/deployment.md §7)."
