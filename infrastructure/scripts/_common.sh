# Funções comuns de backup.sh e restore.sh (carregado com ".", não executar diretamente).
# Variáveis aceitas: ALTUM_COMPOSE_FILE, ALTUM_ENV_FILE, ALTUM_PROJECT (padrão: o "name" do docker-compose.yml).

# No Git Bash (Windows), impede a conversão de caminhos como /tmp nos argumentos do docker.
export MSYS_NO_PATHCONV=1

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
REPO_DIR="$(cd "$SCRIPT_DIR/../.." && pwd)"
COMPOSE_FILE="${ALTUM_COMPOSE_FILE:-$REPO_DIR/infrastructure/docker-compose.yml}"
ENV_FILE="${ALTUM_ENV_FILE:-$REPO_DIR/.env}"
HELPER_IMAGE_UID=1654 # usuário "app" da imagem da API (aspnet)

# Contagens gravadas no manifesto e conferidas após a restauração.
COUNT_TABLES="Users Properties Owners Clients Leads Negotiations RentalContracts RentalCharges RentalPayments RentalAdjustments OwnerTransfers Documents PropertyImages AuditLogs"

host_path() { if command -v cygpath >/dev/null 2>&1; then cygpath -m "$1"; else printf '%s' "$1"; fi; }

dc() {
  if [ -n "${ALTUM_PROJECT:-}" ]; then
    docker compose -f "$(host_path "$COMPOSE_FILE")" --env-file "$(host_path "$ENV_FILE")" -p "$ALTUM_PROJECT" "$@"
  else
    docker compose -f "$(host_path "$COMPOSE_FILE")" --env-file "$(host_path "$ENV_FILE")" "$@"
  fi
}

log() { printf '[%s] %s\n' "$(date '+%H:%M:%S')" "$*"; }
fail() { printf 'ERRO: %s\n' "$*" >&2; exit 1; }

container_of() { dc ps -q "$1" 2>/dev/null | head -n 1; }

wait_healthy() { # serviço, tempo máximo em segundos
  service="$1"; timeout="${2:-180}"; elapsed=0
  while :; do
    id="$(container_of "$service")"
    status="$( [ -n "$id" ] && docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}{{.State.Status}}{{end}}' "$id" 2>/dev/null || echo missing)"
    [ "$status" = "healthy" ] && return 0
    [ "$elapsed" -ge "$timeout" ] && fail "o serviço $service não ficou saudável em ${timeout}s (status: $status)"
    sleep 3; elapsed=$((elapsed + 3))
  done
}

# Executa SQL no banco da aplicação como root, dentro do container (senha lida do ambiente do container).
mysql_query() {
  dc exec -T mysql bash -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -N -B "$MYSQL_DATABASE" -e "$1"' _ "$1"
}

table_counts() { # imprime "Tabela=quantidade" por linha
  sql=""
  for t in $COUNT_TABLES; do
    [ -n "$sql" ] && sql="$sql UNION ALL "
    sql="${sql}SELECT '$t', COUNT(*) FROM \`$t\`"
  done
  mysql_query "$sql" | tr '\t' '='
}

# Container auxiliar com o volume de arquivos montado (funciona com a API parada).
start_helper() {
  HELPER="altum-helper-$$"
  dc run -d --no-deps --name "$HELPER" --user root --entrypoint sleep api infinity >/dev/null
}
stop_helper() { [ -n "${HELPER:-}" ] && docker rm -f "$HELPER" >/dev/null 2>&1 || true; }

sha256_of() {
  if command -v sha256sum >/dev/null 2>&1; then sha256sum "$1" | cut -d' ' -f1; else shasum -a 256 "$1" | cut -d' ' -f1; fi
}
size_of() { wc -c < "$1" | tr -d ' '; }
