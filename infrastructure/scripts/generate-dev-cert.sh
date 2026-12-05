#!/usr/bin/env sh
# Gera um certificado AUTOASSINADO para testes locais do Nginx (navegador exibirá aviso).
# Em produção, use um certificado da CA interna da empresa ou mkcert (docs/deployment.md §3).
# Uso: infrastructure/scripts/generate-dev-cert.sh [nome-do-host]
set -eu
HOST="${1:-altum.local}"
DIR="$(cd "$(dirname "$0")/.." && pwd)/nginx/certs"
mkdir -p "$DIR"
# No Git Bash (Windows) o openssl precisa de caminho Windows e de -subj sem conversão de caminho.
if command -v cygpath >/dev/null 2>&1; then DIR="$(cygpath -m "$DIR")"; fi
MSYS_NO_PATHCONV=1 openssl req -x509 -nodes -newkey rsa:2048 -days 825 \
  -keyout "$DIR/altum.key" -out "$DIR/altum.crt" \
  -subj "/CN=$HOST" \
  -addext "subjectAltName=DNS:$HOST,DNS:localhost,IP:127.0.0.1"
echo "Certificado gerado em $DIR (válido para $HOST, localhost e 127.0.0.1)."
