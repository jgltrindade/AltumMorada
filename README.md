# Altum Morada

![Altum Morada — gestão imobiliária](docs/portfolio/capa-marca.png)

Sistema de gestão imobiliária para uma única imobiliária (compra, venda e locação), executado em servidor local e
acessado pelos navegadores da rede da empresa.

> **Status: MVP concluído — Fase 8 (Validação) encerrada em 2026-12-06.** Revisão de segurança
> ([`docs/security.md`](docs/security.md)), testes E2E contra o stack implantado ([`tests/e2e/`](tests/e2e/README.md)),
> backup e restauração testados em outro ambiente e uso simultâneo validado
> ([`docs/deployment.md`](docs/deployment.md) §10). Fases anteriores: imóveis, ofertas, proprietários e clientes (4);
> leads, roleta, negociações e visitas (5); locações (6); dashboard, relatórios, documentos, auditoria e configurações (7).
> Próximo passo: implantação no servidor da imobiliária. Plano em [`docs/planning.md`](docs/planning.md).

## Funcionalidades (MVP)

- Imóveis (bem físico) e ofertas de venda/locação independentes, galeria de imagens, características, corretores.
- Proprietários e coproprietários com participação percentual; clientes com contatos, endereços e perfis de interesse.
- CRM de leads (Kanban e tabela) com roleta Round-Robin por presença confirmada via QR Code.
- Negociações, visitas e propostas.
- **Locações**: contratos, partes, garantias, cobranças por competência, pagamentos parciais com estorno, reajustes aprovados,
  repasses a proprietários, ocorrências e manutenção.
- **Administração**: dashboard, relatórios financeiros e comerciais, documentos com download autorizado, consulta de
  auditoria e configurações.

## Stack

| Camada | Tecnologia |
|---|---|
| Frontend | React, TypeScript, Vite, Tailwind CSS, shadcn/ui, Lucide, React Router, TanStack Query, React Hook Form, Zod |
| Backend | C#, ASP.NET Core Web API (.NET 10 LTS), EF Core 10, FluentValidation, OpenAPI/Swagger |
| Banco | MySQL 8.4 LTS |
| Infra | Docker Compose, Nginx (TLS + proxy reverso), volumes locais |
| Testes | xUnit v3, `WebApplicationFactory`, MySQL real; Vitest; E2E em Node contra o stack (Nginx/HTTPS) |

## Estrutura

```
backend/         solução .NET (Domain, Application, Infrastructure, API + testes)
frontend/        SPA React
infrastructure/  docker-compose, nginx, mysql, scripts de backup/restauração
docs/            especificação e documentação técnica
tests/e2e/       testes E2E contra o stack implantado (aceite, restauração, concorrência)
storage/         dados locais (não versionado)
```

## Requisitos

- **Desenvolvimento:** .NET SDK 10, Node.js 26 LTS, MySQL 8.4 (local ou em container), Git.
- **Produção:** Docker Engine + Compose (Linux) ou Docker Desktop com WSL 2 (Windows). Ver [`docs/deployment.md`](docs/deployment.md).

## Instalação e execução

```bash
cp .env.example .env            # preencher segredos (senhas, JWT_SIGNING_KEY, admin inicial)

# Desenvolvimento
docker compose -f infrastructure/docker-compose.dev.yml --env-file .env up -d   # MySQL em 127.0.0.1:3307
dotnet run --project backend/src/AltumMorada.API --launch-profile http          # API em http://localhost:5004 (Swagger: /api/docs)
cd frontend && npm install && npm run dev                                       # SPA em http://localhost:5173

# Produção (servidor local) — detalhes em docs/deployment.md
infrastructure/scripts/generate-dev-cert.sh     # ou certificado da CA interna em infrastructure/nginx/certs/
docker compose -f infrastructure/docker-compose.yml --env-file .env up -d mysql
docker compose -f infrastructure/docker-compose.yml --env-file .env run --rm api --migrate --seed
docker compose -f infrastructure/docker-compose.yml --env-file .env up -d --build
```

## Migrations e seed

```bash
dotnet tool restore --tool-manifest backend/dotnet-tools.json
dotnet ef migrations add <Nome> -p backend/src/AltumMorada.Infrastructure -s backend/src/AltumMorada.API
dotnet run --project backend/src/AltumMorada.API -- --migrate --seed   # em Development já ocorre no start
```

## Usuários de demonstração

Em `Development`, com `SEED_DEMO_USERS=true`, o seed cria `administrador@altum.local`, `gerente@altum.local`,
`corretor@altum.local` e `assistente@altum.local` com a senha definida em `SEED_DEMO_PASSWORD` no `.env` (nunca versionado). O administrador
inicial vem de `SEED_ADMIN_EMAIL`/`SEED_ADMIN_PASSWORD` e precisa trocar a senha no primeiro acesso.
Usuários de demonstração nunca são criados em produção. O seed também cria o catálogo de características de imóveis
e as sequências de códigos (`IM-000001`…).

Imagens de imóveis ficam em `Storage:Root` (desenvolvimento: `storage/` na raiz do repositório, não versionado;
Docker: volume `/data/storage`) e só são servidas pela API, com autorização.

## Testes

```bash
cd backend && dotnet test AltumMorada.slnx   # unitários + integração (MySQL real: ALTUM_TEST_MYSQL ou Docker/Testcontainers)
                                             # rodar dentro de backend/: o global.json (Microsoft.Testing.Platform) fica lá
cd frontend && npm run lint && npm test && npm run build
cd frontend && npm run preview               # build servido com a CSP/cabeçalhos do Nginx (http://localhost:4173)
node tests/e2e/acceptance.mjs                # E2E contra o stack implantado (variáveis em tests/e2e/README.md)
```

## Backup e restauração

```bash
infrastructure/scripts/backup.sh /srv/backups/altum --keep 14     # Windows: backup.ps1 -Destination D:BackupsAltum -Keep 14
infrastructure/scripts/restore.sh /srv/backups/altum/altum-backup-AAAAMMDD-HHMMSS   # Windows: restore.ps1 -Source …
```

O backup gera `db.sql.gz`, `storage.tar.gz` e `manifest.json` (hashes e contagens); a restauração confere os hashes,
exige digitar o nome do projeto e confere as contagens ao final.

Detalhes, agendamento e retenção em [`docs/deployment.md`](docs/deployment.md).

## Documentação

| Documento | Conteúdo |
|---|---|
| [`docs/planning.md`](docs/planning.md) | Diagnóstico, versões, plano por fases, riscos, decisões pendentes |
| [`docs/architecture.md`](docs/architecture.md) | Camadas, autenticação, persistência, storage, frontend, testes |
| [`docs/database.md`](docs/database.md) | Modelo de dados, convenções e constraints |
| [`docs/business-rules.md`](docs/business-rules.md) | Permissões, roleta, contratos, cobranças, pagamentos, reajustes, repasses, documentos, configurações, relatórios |
| [`docs/deployment.md`](docs/deployment.md) | Implantação local, TLS, backup, restauração e roteiro de validação |
| [`docs/security.md`](docs/security.md) | Revisão de segurança, exceções de autorização e riscos aceitos |
| [`tests/e2e/README.md`](tests/e2e/README.md) | Testes E2E contra o stack implantado |
| [`CLAUDE.md`](CLAUDE.md) | Instruções permanentes para desenvolvimento assistido |
