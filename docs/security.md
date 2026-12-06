# Altum Morada — Revisão de Segurança (Fase 8)

Revisão feita em 2026-12-06 sobre o código da Fase 7 (commit `8993a63`) e o stack de produção
(`infrastructure/docker-compose.yml`). Escopo: autenticação, autorização, proteção de dados (LGPD), uploads,
cabeçalhos, infraestrutura e dependências. Cada item tem evidência (teste automatizado ou verificação registrada).

## 1. Resumo

| Área | Situação | Evidência |
|---|---|---|
| Autorização em todo endpoint | ✅ Todo endpoint exige permissão, salvo 6 públicos e 6 só autenticados, revisados | `IntegrationTests/Security/EndpointAuthorizationTests` (falha se surgir endpoint novo sem permissão) |
| Escopo de dados (corretor vê só a carteira) | ✅ 404 fora do escopo | Testes de integração de cada módulo; E2E (download de documento fora do escopo → 404) |
| Sessão | ✅ Tokens só em cookies HttpOnly + Secure + SameSite=Strict; nenhum token no corpo | `AuthenticationTests`; E2E passo 2 |
| CSRF | ✅ Double-submit em toda requisição que altera estado | `AuthenticationTests`; E2E (login sem token → 403) |
| Força bruta | ✅ 10 logins/min por IP + bloqueio da conta após 5 falhas (15 min); mensagem genérica e tempo constante para e-mail inexistente | `AuthService`; E2E (429 observado e respeitado) |
| Senhas | ✅ Hash com rehash automático; mínimo de caracteres; troca obrigatória da senha inicial/temporária | `PasswordRules`, `UserManagementTests` |
| LGPD em logs e auditoria | ✅ Logs sem dados pessoais (só ids, rotas, códigos); auditoria mascara CPF/CNPJ, conta bancária, chave PIX, senhas e tokens | Revisão de todas as chamadas `Log*`; `AuditLogger.Sanitize`; E2E (auditoria sem conta bancária nem senha) |
| Uploads | ✅ Assinatura binária + extensão coerente; tamanho limitado; nome físico gerado; download só pela API com `nosniff`, CSP `sandbox`, `attachment` | `ImageInspector`, `DocumentInspector`, `DocumentTests`; E2E (executável renomeado para .pdf → 400) |
| SQL injection | ✅ Nenhum SQL concatenado: só LINQ e `FromSql`/`ExecuteSql` interpolados (parametrizados) | Busca por `FromSqlRaw`/`ExecuteSqlRaw`/`MySqlCommand` no código de produção: nenhuma ocorrência |
| XSS | ✅ Sem `dangerouslySetInnerHTML`/`innerHTML`/`eval`; CSP `script-src 'self'`; nada em `localStorage` | Busca no frontend; build validado sob a CSP de produção (`npm run preview`) sem violações |
| Cabeçalhos | ✅ CSP, HSTS, X-Frame-Options DENY, nosniff, Referrer-Policy, Permissions-Policy; Nginx sem versão (`server_tokens off`); Kestrel sem cabeçalho `Server` | `security-headers.conf`; E2E passo 1 |
| Rede | ✅ MySQL sem porta publicada e em rede `internal`; Nginx é o único ponto de entrada; storage nunca servido pelo Nginx | `docker-compose.yml` |
| Containers | ✅ API roda como usuário sem privilégios (`app`, uid 1654); Swagger desligado em produção; migrations nunca automáticas em produção | `backend/Dockerfile`, `appsettings.json` |
| Segredos | ✅ `.env`, certificados, `storage/` e `backups/` fora do Git; nenhum segredo no repositório; `JWT_SIGNING_KEY` ≥ 64 caracteres validado na partida; cookies sem `Secure` recusados fora de desenvolvimento | `.gitignore`, `Program.cs`, busca por senhas no `git grep` |
| Dependências | ✅ Sem vulnerabilidades conhecidas | `dotnet list package --vulnerable --include-transitive` e `npm audit`: 0 |
| Concorrência | ✅ Disputas pelo mesmo registro terminam em um único vencedor; deadlock vira 409 `transient` | `tests/e2e/concurrency.mjs`; testes de concorrência do backend |

## 2. Correções feitas nesta revisão

1. **Deadlock/espera de bloqueio (MySQL 1213/1205) virava 500.** Agora retorna 409 com código `transient` e mensagem
   pedindo para repetir (o MySQL desfez a transação; repetir é seguro). Registrado como aviso, não como erro.
2. **Kestrel anunciava `Server: Kestrel`.** Removido (`AddServerHeader = false`).
3. **Novo teste de cobertura de autorização** (`EndpointAuthorizationTests`): lista as exceções revisadas e quebra o
   build de testes se um endpoint novo for publicado sem `[RequirePermission]`.
4. **CSP conferida antes da implantação:** `npm run preview` aplica os mesmos cabeçalhos do Nginx (lidos de
   `security-headers.conf`), e a validação no navegador não encontrou violações (dashboard, galeria, QR, contrato com
   download, relatórios, configurações).

## 3. Exceções revisadas (endpoints sem permissão específica)

| Endpoint | Motivo |
|---|---|
| `GET /api/auth/csrf`, `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout` | Fluxo de autenticação (anônimos; com CSRF e limite de taxa) |
| `/api/health/live`, `/api/health/ready` | Health checks do container (não expõem dados) |
| `GET /api/auth/me`, `POST /api/auth/change-password`, `GET/DELETE /api/auth/sessions…` | Dados e sessões do próprio usuário (inclusive com troca de senha pendente) |
| `GET /api/dashboard` | Cada seção é calculada só com a permissão do módulo e no escopo do usuário |
| `GET /api/settings/company` | Cabeçalho de impressão (nome, CNPJ, contato da imobiliária) |

## 4. Riscos aceitos e recomendações operacionais

| Item | Decisão |
|---|---|
| Container do Nginx com processo mestre como root | Aceito: imagem oficial; workers sem privilégio; precisa das portas 80/443. Alternativa futura: `nginx-unprivileged` com portas altas e redirecionamento no host |
| Sem criptografia de colunas (dados bancários) | Aceito no MVP (decisão D9): acesso por permissão específica, mascaramento na UI/auditoria; proteger disco e backups |
| HSTS de 1 dia | Intencional enquanto o certificado da CA interna não está estabilizado; elevar para 1 ano depois da implantação |
| Limite de login por IP atrás de NAT | Se várias estações saírem pelo mesmo IP (proxy corporativo), ajustar `RateLimits:LoginPerMinute`; o bloqueio por conta continua valendo |
| Backups contêm dados pessoais | Guardar fora do servidor, com acesso restrito e preferencialmente cifrados (BitLocker/LUKS no disco de destino) |
| Retenção de auditoria | Sem expurgo automático no MVP; definir prazo com o jurídico (registros financeiros têm guarda legal) |

## 5. Como repetir a revisão

```bash
cd backend && dotnet test AltumMorada.slnx                                  # inclui a cobertura de autorização
dotnet list backend/AltumMorada.slnx package --vulnerable --include-transitive
cd frontend && npm audit && npm run build && npm run preview                # navegar e conferir o console (CSP)
node tests/e2e/acceptance.mjs                                               # contra o stack (tests/e2e/README.md)
```
