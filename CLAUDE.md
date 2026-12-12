# CLAUDE.md — Altum Morada

Instruções permanentes para trabalhar neste repositório. Especificação original em `docs/Altum_Morada_Prompt_Mestre_Claude_Code.md`
e `docs/Altum_Morada_Documentacao_Tecnica.docx`. Em caso de conflito entre docs, prevalecem as decisões registradas aqui e em `docs/planning.md`.

## Produto

Gestão imobiliária **single-company** (sem multi-tenancy/SaaS), servidor local, acesso pela LAN.
**Prioridade máxima:** gestão de imóveis, contratos de locação e integridade financeira. Roleta de leads é secundária.

## Fase atual

**Fase 8 concluída — MVP completo (fases 1–8).** Próximo passo: implantação no servidor da imobiliária (repetir a restauração
na máquina de destino; `docs/deployment.md` §10). Evoluções entram como incrementos com o mesmo rigor (build, testes, docs).
Ver `docs/planning.md` §7 e `docs/security.md`.

## Arquitetura (resumo)

- `backend/src`: `AltumMorada.Domain` → `Application` → `Infrastructure` → `API`. Testes em `backend/tests` (`UnitTests`, `IntegrationTests`).
- Organização por **feature** em cada camada. Casos de uso = classes simples registradas no DI. **Sem MediatR, sem repositório genérico.**
- Controllers finos: recebem DTO, chamam caso de uso, devolvem resultado. Regra de negócio **nunca** em controller nem só no frontend.
- `frontend/`: SPA React servida pelo Nginx na mesma origem da API (`/api`).
- Detalhes: `docs/architecture.md`.

## Versões fixadas (verificadas em 2026-12-05)

- .NET 10 LTS, EF Core 10.0.x, provedor **`MySql.EntityFrameworkCore` 10.0.x (Oracle)** — Pomelo não suporta EF Core 10.
- MySQL 8.4 (imagem `mysql:8.4.9`; local: serviço `MySQL84` 8.4.9).
- Node 26 LTS; React 19, Vite 8, Tailwind 4, TanStack Query 5, React Router 8, Zod 4. QR Code no navegador com `uqr` 0.1.3 (fixada).
- Versões de pacotes centralizadas em `backend/Directory.Packages.props`. Antes de adicionar/atualizar pacote, confirmar compatibilidade com net10/EF Core 10.

## Convenções de dados (obrigatórias)

- Dinheiro `decimal` / `DECIMAL(18,2)`; percentuais `DECIMAL(9,6)`; participação `DECIMAL(7,4)`. Nunca `float/double` para valores.
- Arredondamento `MidpointRounding.AwayFromZero`, 2 casas, por item.
- Instantes em UTC (`DateTime` Kind Utc, `DATETIME(6)`); datas civis com `DateOnly` (`DATE`); exibição em `America/Sao_Paulo`.
- Usar `TimeProvider` (injeção) — nunca `DateTime.Now`/`UtcNow` direto em regra de negócio.
- Enums persistidos como string.
- Migrations sempre versionadas; nunca editar migration já aplicada em ambiente compartilhado; nunca `EnsureCreated`.
- Registros financeiros (cobranças, pagamentos, reajustes, repasses) **não são apagados**: cancelamento/estorno rastreável.
- Operações críticas em transação explícita com `SELECT … FOR UPDATE`; índices únicos como última barreira contra duplicidade.

## Segurança

- Autorização por permissão em **todo** endpoint (`[RequirePermission]`); escopo de dados na Application. Exceção nova só
  com justificativa em `EndpointAuthorizationTests` e `docs/security.md` §3.
- Tokens em cookies HttpOnly; CSRF double-submit (`X-CSRF-Token`). Não expor tokens ao JavaScript.
- Nunca registrar em log/auditoria: senhas, tokens, documentos completos, dados bancários completos.
- Uploads: validar extensão, tamanho e assinatura binária; nome físico gerado; download só pela API.
- Nunca versionar `.env`, certificados, `storage/`, backups. Nunca commitar credenciais (inclusive de teste reais).

## Frontend

- TypeScript strict; evitar `any` (usar `unknown` + validação Zod nas bordas).
- Dados do servidor sempre via TanStack Query + API real — **proibido** dado estático simulando operação.
- Toda página: estados de carregamento, vazio, erro e sucesso. Todo botão executa ação real.
- Identidade ("corporativo moderno", 2026-12-09): fundo cinza-claro, cartões brancos com borda e sombra sutis, azul-marinho
  institucional como única cor de marca, verde (positivo), vermelho (alerta/atraso), âmbar (atenção), fonte Public Sans,
  barra lateral branca com contadores e usuário no rodapé, ícones Lucide. Tokens em `src/index.css`.
- CSP de produção: sem script inline, `eval` ou recursos externos. Conferir com `npm run build && npm run preview`.
- Reutilizar o design system (`docs/architecture.md` §6): `DataTable`, `PageHeader`, `FormField`, `ConfirmDialog`, estados de `States.tsx`.
- Novo módulo = item em `app/navigation.ts` (com permissão) + rota `lazy` com `RequirePermission`. Nunca adicionar item de menu sem tela funcional.
- Feature no frontend: `features/<x>/{schemas,api,hooks}.ts` (Zod espelhando os DTOs) + páginas em `pages/<x>/`.

## Comandos

```bash
dotnet build backend/AltumMorada.slnx
cd backend && dotnet test AltumMorada.slnx   # precisa rodar em backend/ (global.json com Microsoft.Testing.Platform)
dotnet ef migrations add <Nome> -p backend/src/AltumMorada.Infrastructure -s backend/src/AltumMorada.API
cd frontend && npm run dev | npm run build | npm run lint | npm test
docker compose -f infrastructure/docker-compose.dev.yml --env-file .env up -d          # MySQL dev em 127.0.0.1:3307
docker compose -f infrastructure/docker-compose.yml --env-file .env up -d --build      # stack completo (HTTPS)
infrastructure/scripts/backup.sh [destino] [--keep N] | restore.sh <pasta>          # ou .ps1 no Windows
node tests/e2e/acceptance.mjs | verify-restore.mjs | concurrency.mjs               # E2E contra o stack (tests/e2e/README.md)
node tests/e2e/demo-data.mjs                                                         # dados fictícios no banco de dev (só localhost, uma vez)
```

## Ambiente de desenvolvimento conhecido

- Windows 11; MySQL 8.4.9 local em execução (serviço `MySQL84`).
- WSL 3.0.5 (reinstalado em 2026-12-05 após corrupção do pacote da Store) e Docker Desktop 4.99 / Engine 29.9.3 funcionando.
  O Docker Desktop não inicia sozinho: se `docker info` falhar, rodar `docker desktop start`.
- Testes de integração usam MySQL real via `ALTUM_TEST_MYSQL` (banco `altum_test_<id>` criado/removido por execução) ou, sem a variável, Testcontainers (`mysql:8.4.9`). Nunca usar banco em memória para testar transações/constraints.
- `dotnet test` roda no Microsoft.Testing.Platform (`backend/global.json`); não adicionar `Microsoft.NET.Test.Sdk`/VSTest.
- Provedor Oracle: `DateOnly` precisa do conversor da convenção; `DateOnly.AddDays` não traduz em LINQ; colunas geradas saem `VIRTUAL`.
- Preview: `.claude/launch.json` tem `api` (porta 5004) e `web` (5173). Pare o `api` antes de `dotnet build` (lock de DLL).
  Em Development a API lê o `.env` e conecta no MySQL do Compose dev (`127.0.0.1:3307`, contêiner `altum-mysql-dev`), não
  no serviço `MySQL84`: suba o Compose dev antes (a API aplica migrations e seed ao iniciar).

## Regras de trabalho

1. Inspecionar antes de alterar; não sobrescrever código sem justificativa.
2. Incrementos pequenos e verificáveis; build e testes verdes antes de declarar concluído.
3. Perguntar somente quando a ambiguidade alterar arquitetura ou regra de negócio; caso contrário, seguir os padrões de `docs/business-rules.md` e registrar.
4. Registrar decisões relevantes em `docs/architecture.md` §9 (ADR) e atualizar `docs/database.md`/`docs/business-rules.md` no mesmo incremento.
5. Não fazer alterações destrutivas no banco sem backup e validação.
