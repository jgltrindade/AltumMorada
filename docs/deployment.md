# Altum Morada — Implantação Local

Status: **Fase 8** — stack de produção (`infrastructure/docker-compose.yml`, Nginx com TLS, API e MySQL), scripts de
backup/restauração e testes E2E validados em 2026-12-06 (ver §10). Atualize este documento quando mudarem.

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

Scripts: `infrastructure/scripts/backup.sh` (Linux, Git Bash) e `backup.ps1` (Windows PowerShell 5.1+), mesmo formato.

```bash
infrastructure/scripts/backup.sh /srv/backups/altum --keep 14
```
```powershell
powershell -ExecutionPolicy Bypass -File infrastructurescriptsackup.ps1 -Destination D:BackupsAltum -Keep 14
```

- Banco: `mysqldump --single-transaction --routines --triggers --events --set-gtid-purged=OFF` executado **dentro** do
  container do MySQL (sem expor a porta), compactado com gzip. Snapshot consistente sem parar o sistema.
- Arquivos: `tar` do volume de storage num container auxiliar (imagem da API, volume montado), que funciona mesmo com
  a API parada. Ordem: banco primeiro, arquivos depois — todo arquivo citado no dump já existe no storage.
- Os arquivos saem dos containers por `docker cp` (nada binário passa pelo pipe do PowerShell 5.1, que o corromperia).
- Manifesto `manifest.json`: data, versão da aplicação (`APP_VERSION`), versão do schema (última migration), SHA-256 e
  tamanho de cada arquivo e contagens das tabelas principais (conferidas na restauração).
- Pasta: `altum-backup-AAAAMMDD-HHMMSS/{db.sql.gz, storage.tar.gz, manifest.json}` (hora UTC). `--keep N`/`-Keep N`
  apaga as pastas `altum-backup-*` mais antigas além das N mais recentes; sem a opção, nada é apagado.
- Variáveis/parâmetros: `ALTUM_ENV_FILE`/`-EnvFile` (padrão `.env` da raiz), `ALTUM_COMPOSE_FILE`/`-ComposeFile`,
  `ALTUM_PROJECT`/`-Project` (padrão: `name` do Compose, `altum-morada`).
- Agendamento diário fora do horário comercial:
  - Linux (cron do root): `30 2 * * * cd /opt/altum-morada && infrastructure/scripts/backup.sh /srv/backups/altum --keep 14 >> /var/log/altum-backup.log 2>&1`
  - Windows (Agendador de Tarefas): ação `powershell.exe` com argumentos
    `-NoProfile -ExecutionPolicy Bypass -File C:altum-moradainfrastructurescriptsackup.ps1 -Destination D:BackupsAltum -Keep 14`,
    "Executar estando o usuário conectado ou não", conta com acesso ao Docker.
- Retenção sugerida: 14 diários no servidor + cópias semanais/mensais (4/12) fora dele. **Cópia obrigatória fora do servidor.**
- Backups contêm dados pessoais e bancários: destino com acesso restrito e, de preferência, disco cifrado. No Linux o
  script cria os arquivos com `umask 077`.

## 7. Restauração

Scripts: `infrastructure/scripts/restore.sh <pasta> [--yes]` e `restore.ps1 -Source <pasta> [-Yes]`.

1. Confere SHA-256 de `db.sql.gz` e `storage.tar.gz` contra o manifesto (arquivo alterado ou corrompido → aborta antes
   de qualquer mudança).
2. Mostra origem, data, versão e schema do backup e exige digitar o **nome do projeto** do destino (`--yes` dispensa,
   para automação).
3. Para `web` e `api`, sobe só o `mysql` (num ambiente novo, ele é criado vazio com as credenciais do `.env` de destino).
4. Recria o banco (`DROP`/`CREATE DATABASE`) e importa o dump. As permissões do usuário da aplicação são por nome do banco.
5. Esvazia o volume de storage e extrai os arquivos (dono = usuário da API).
6. Aplica migrations pendentes (`api --migrate`: backup de versão anterior em aplicação mais nova) e sobe tudo.
7. Confere as contagens das tabelas contra o manifesto; divergência → erro.
8. Verifique login e abra alguns documentos (ou rode `tests/e2e/verify-restore.mjs`, §10).

Os segredos do destino (senhas do MySQL, `JWT_SIGNING_KEY`) podem ser diferentes dos da origem: o dump não depende deles.
Sessões abertas na origem não valem no destino (chave JWT diferente). Não restaure um backup de schema **mais novo** que a
aplicação instalada: atualize a aplicação antes.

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
- Build com os cabeçalhos de produção: `npm run build && npm run preview` em `frontend/` (http://localhost:4173) aplica
  a CSP e os demais cabeçalhos de `infrastructure/nginx/security-headers.conf` — use para conferir que nada viola a CSP.

## 10. Validação da implantação (Fase 8)

Roteiro para cada implantação ou atualização relevante (scripts em `tests/e2e/`, detalhes no README de lá):

1. `acceptance.mjs` contra o ambiente (cria dados de teste: use homologação ou desative os usuários `e2e-*` depois).
2. `concurrency.mjs` com o número de usuários esperado.
3. Backup na origem, restauração **em outro ambiente** (outra máquina ou outro projeto Docker com segredos próprios) e
   `verify-restore.mjs` no destino.

Registro da validação de 2026-12-06 (Windows 11, Docker Desktop, imagens `altum-morada/*:fase8`):

| Item | Resultado |
|---|---|
| Fluxos essenciais (critérios 1–12) pelo Nginx em HTTPS | 64 verificações, 0 falhas |
| Uso simultâneo (critério 14): 9 usuários por 60 s, carga mista + 4 disputas | ~25 mil requisições (5 mil escritas), 0 erros 5xx, 0 negações, p95 31 ms; cada disputa com um único vencedor |
| Backup `backup.sh` → restauração `restore.sh` em outro projeto Docker (segredos e volumes próprios) | Hashes e contagens conferidos; `verify-restore.mjs` 12/12 (documentos, anexo de garantia e imagem idênticos) |
| Backup `backup.ps1` → restauração `restore.ps1` (Windows PowerShell 5.1) | Contagens conferidas; `verify-restore.mjs` 12/12 |
| Backup adulterado / confirmação errada | Restauração recusada sem alterar nada |

Pendente para a implantação real: repetir a restauração na **máquina de destino** (ou em outra máquina física) com o
certificado da CA interna instalado nas estações.
