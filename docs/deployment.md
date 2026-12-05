# Altum Morada — Implantação Local

Status: **Fase 2** — `infrastructure/docker-compose.yml`, Nginx (TLS + proxy) e imagens validados localmente
(migrate, seed, health checks e login por HTTPS). Scripts de backup/restauração: Fase 8. Atualize este documento quando mudarem.

## 1. Topologia

```
Rede da imobiliária
  ├── Estações (navegador)  ──HTTPS 443──►  Servidor Altum Morada (Docker)
  │                                          ├── web    (Nginx: SPA + proxy /api)   porta publicada 443 (e 80 → redirect)
  │                                          ├── api    (ASP.NET Core)               somente rede interna
  │                                          └── mysql  (MySQL 8.4.9)                somente rede interna, sem porta publicada
  └── Destino de backup externo (NAS / disco removível / outro servidor)
```

Volumes nomeados:
| Volume | Conteúdo |
|---|---|
| `altum-morada_mysql_data` | `/var/lib/mysql` |
| `altum-morada_storage` | `/data/storage` (imagens e documentos) — montado apenas na API |
| `altum_backups` (bind mount opcional) | saídas dos scripts de backup |

## 2. Requisitos do servidor

- Linux (recomendado: Ubuntu Server LTS) com Docker Engine + Compose plugin, **ou** Windows 10/11 Pro/Server com
  Docker Desktop (WSL 2 habilitado).
- 4 vCPU, 8 GB RAM, SSD com espaço para banco + arquivos + ≥ 3 backups locais.
- IP fixo na rede; nome interno (ex.: `altum.local`) configurado no DNS do roteador/AD ou no arquivo `hosts` das estações.
- Relógio sincronizado (NTP) — essencial para expiração de tokens, QR e presença.
- Nobreak recomendado (MySQL).

## 3. Configuração

1. Copiar `.env.example` para `.env` e preencher (o `.env` **não** é versionado):
   - `MYSQL_ROOT_PASSWORD`, `MYSQL_PASSWORD` — senhas fortes e distintas.
   - `JWT_SIGNING_KEY` — ≥ 64 bytes aleatórios (ex.: `openssl rand -base64 64`).
   - `APP_PUBLIC_URL` — `https://altum.local` (usado no QR de presença e em links).
   - `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` — apenas para o primeiro start; a senha deve ser trocada no primeiro acesso.
2. Certificado TLS: gerar com a CA interna da empresa ou `mkcert` (`mkcert -install` na máquina da CA; `mkcert altum.local`),
   salvar como `infrastructure/nginx/certs/altum.crt` e `altum.key` (não versionados) e instalar o certificado raiz nas estações.
   Para testes, `infrastructure/scripts/generate-dev-cert.sh [host]` gera um certificado autoassinado (o navegador exibirá aviso).
   Sem HTTPS, os cookies `Secure` não funcionam fora de `localhost` (ver `planning.md` R3).
3. Opcionais no `.env`: `HTTP_PORT`/`HTTPS_PORT` (padrão 80/443), `APP_SERVER_NAME` (padrão `altum.local`), `APP_VERSION` (tag das imagens).

## 4. Primeira execução

A partir da raiz do repositório (`C="docker compose -f infrastructure/docker-compose.yml --env-file .env"`):

```bash
$C build                              # imagens altum-morada/api e altum-morada/web
$C up -d mysql                        # aguarde "healthy"
$C run --rm api --migrate --seed      # migrations + perfis, permissões, configurações e admin inicial
$C up -d
$C ps                                 # todos "healthy"
```

Health checks: `mysql` (`mysqladmin ping`), `api` (`dotnet AltumMorada.API.dll --healthcheck` → `/api/health/ready`),
`web` (`/healthz` na porta 80). O administrador inicial é obrigado a trocar a senha no primeiro acesso.
Usuários de demonstração **nunca** são criados em produção.

Rede: `backend` é `internal` (MySQL e API sem saída para a internet; MySQL sem porta publicada); `web` publica
apenas 80 (redireciona para HTTPS) e 443. Documentação Swagger fica desligada em produção (`Api:EnableDocs`).

## 5. Atualização de versão

1. Executar backup completo (§6) e conferir o arquivo gerado.
2. `$C build` (com `APP_VERSION` novo para manter a imagem anterior disponível).
3. `$C run --rm api --migrate` (migrations nunca são aplicadas automaticamente em produção).
4. `$C up -d` e verificar health checks e login.
5. Em falha: restaurar o backup (§7) e voltar à imagem anterior.

## 6. Backup

Scripts previstos: `infrastructure/scripts/backup.sh` e `backup.ps1`.

- Banco: `mysqldump --single-transaction --routines --triggers --events --set-gtid-purged=OFF` executado **dentro** do container
  (sem expor a porta), compactado com gzip.
- Arquivos: `tar` do volume `altum_storage`.
- Manifesto com data, versão da aplicação, versão do schema (última migration) e SHA-256 de cada arquivo.
- Nome: `altum-backup-AAAAMMDD-HHMMSS/{db.sql.gz, storage.tar.gz, manifest.json}`.
- Agendamento: cron (Linux) ou Agendador de Tarefas (Windows), diário fora do horário comercial.
- Retenção sugerida: 7 diários, 4 semanais, 12 mensais. **Cópia obrigatória fora do servidor.**
- Backups contêm dados pessoais: armazenar em local com acesso restrito (preferencialmente cifrado).

## 7. Restauração

Script previsto: `infrastructure/scripts/restore.sh` / `restore.ps1`.

1. Validar o manifesto e os hashes.
2. Parar `api` e `web`.
3. Recriar o banco (`DROP DATABASE`/`CREATE DATABASE`) — **o script exige confirmação explícita**.
4. Importar `db.sql.gz`; restaurar `storage.tar.gz` no volume.
5. Subir `api` (aplica migrations mais novas, se a versão da aplicação for posterior ao backup) e `web`.
6. Verificar login, contagem de registros e abertura de alguns documentos.

O procedimento deve ser **testado em outra máquina** na Fase 8 (critério de aceite 10).

## 8. Segurança operacional

- Não publicar a porta do MySQL. Para manutenção, usar `docker compose exec mysql mysql …`.
- Firewall do servidor: liberar apenas 443 (e 80 para redirecionamento) na rede interna.
- Acesso externo futuro: somente via VPN; nunca expor MySQL ou a API diretamente à internet.
- Monitorar espaço em disco (banco, storage, backups) e logs (`docker compose logs --since 24h api`).
- Controle físico do servidor; contas de SO com senha forte; atualizações de segurança regulares.

## 9. Desenvolvimento local

- Banco: `docker compose -f infrastructure/docker-compose.dev.yml --env-file .env up -d` (MySQL 8.4.9 em `127.0.0.1:3307`).
  Alternativa: MySQL local com `MYSQL_HOST`/`MYSQL_PORT` no `.env`.
- API: `dotnet run --project backend/src/AltumMorada.API --launch-profile http` (http://localhost:5004; lê o `.env`
  somente em `Development`; aplica migrations e seed, incluindo usuários de demonstração se `SEED_DEMO_USERS=true`).
  Swagger em http://localhost:5004/api/docs.
- Frontend: `npm run dev` em `frontend/` (http://localhost:5173, proxy do Vite para `/api`; cookies funcionam em `localhost`
  com `AUTH_SECURE_COOKIES=false`).
- Testes de integração: `ALTUM_TEST_MYSQL` apontando para um usuário com permissão de criar/remover bancos `altum_test_%`,
  ou Docker disponível (Testcontainers).
