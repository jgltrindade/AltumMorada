# Altum Morada — Arquitetura

Status: **proposta (Fase 1)**. Atualizar à medida que decisões forem implementadas.

## 1. Contexto

Sistema interno de uma única imobiliária (single-company, sem multi-tenancy), executado em servidor local e
acessado por navegadores na rede da empresa. Foco: gestão de imóveis, administração de locações e integridade
financeira. CRM e roleta de leads são secundários.

```
 Estações (navegador) ──HTTPS──► Nginx (altum.local:443)
                                  ├── /            → SPA React (arquivos estáticos)
                                  └── /api/*       → API ASP.NET Core (rede interna do Compose)
                                                       ├── MySQL 8.4 (rede interna, sem porta publicada)
                                                       └── /data/storage (volume: imagens, documentos)
```

## 2. Camadas do backend

| Projeto | Depende de | Contém | Não contém |
|---|---|---|---|
| `AltumMorada.Domain` | — | Entidades, enums, value objects (`Money`, `Percentage`, `Competence`, `CpfCnpj`), regras invariantes puras (ex.: cálculo de saldo, transição de status), exceções de domínio | EF Core, HTTP, I/O |
| `AltumMorada.Application` | Domain | Casos de uso por feature, DTOs, validadores (FluentValidation), interfaces (`IAppDbContext`, `IFileStorage`, `ICurrentUser`, `IAuditWriter`, `IPasswordHasher`), regras de autorização por escopo de dados, cálculos financeiros orquestrados | Controllers, SQL específico |
| `AltumMorada.Infrastructure` | Application, Domain | `AppDbContext`, configurações Fluent API, migrations, interceptores (auditoria, timestamps, versão), storage em disco, hashing, geração de tokens, SQL bruto para bloqueios | Regras de negócio |
| `AltumMorada.API` | Application, Infrastructure | Endpoints (controllers finos), autenticação por cookie/JWT, políticas por permissão, CSRF, rate limiting, `ProblemDetails`, health checks, OpenAPI, composição (DI) | Regras de negócio |

### Organização por feature

```
Application/
  Properties/   CreateProperty.cs, UpdateProperty.cs, PropertyQueries.cs, PropertyDtos.cs, Validators.cs
  Rentals/
    Contracts/  Charges/  Payments/  Adjustments/  Transfers/
  Leads/        Distribution/ (roleta)
  ...
```

Cada caso de uso é uma classe com um método `Handle/ExecuteAsync`, registrada no DI. Sem MediatR (licença comercial
e indireção desnecessária). O `AppDbContext` é usado diretamente via `IAppDbContext`; não há repositório genérico.

### Erros

- Validação → `400` com `ValidationProblemDetails` (campos em camelCase para o React Hook Form).
- Regra de negócio violada → `DomainException`/`BusinessRuleException` → `422` com código estável (`rental.charge.duplicate`).
- Concorrência otimista → `409`.
- Deadlock ou espera de bloqueio esgotada no MySQL (1213/1205) → `409` com código `transient` (repetir é seguro).
- Não encontrado → `404`; sem permissão → `403`; sem sessão → `401`.

## 3. Autenticação e autorização

### Fluxo

1. `POST /api/auth/login` (e-mail + senha, rate limited, mensagem genérica em falha, bloqueio temporário após N tentativas).
2. Resposta define cookies:
   - `am_at` — JWT de acesso, 15 min, `HttpOnly; Secure; SameSite=Strict; Path=/api`.
   - `am_rt` — refresh token opaco (256 bits), `HttpOnly; Secure; SameSite=Strict; Path=/api/auth`.
   - `am_csrf` — token CSRF aleatório, **não** HttpOnly, lido pelo frontend e enviado em `X-CSRF-Token`.
3. `POST /api/auth/refresh` rotaciona o refresh token: o anterior é marcado como substituído. Reuso de um token já
   rotacionado revoga **toda a família** (sessão comprometida).
4. `POST /api/auth/logout` revoga a família atual e limpa os cookies.
5. Sessões: `GET /api/auth/sessions` lista famílias ativas (dispositivo, IP, último uso); usuário pode revogar as suas;
   administrador pode revogar de qualquer usuário.
6. Redefinição administrativa: administrador gera senha temporária (exibida uma única vez) com `MustChangePassword=true`;
   todas as sessões do usuário são revogadas.

Refresh tokens são armazenados apenas como hash SHA-256. Desativar um usuário revoga suas sessões.

### Permissões

- Perfis (`Roles`): Administrador, Gerente, Corretor, Assistente — seed com permissões padrão, editáveis pelo administrador.
- Permissões são códigos (`users.manage`, `properties.read`, `properties.write`, `rentals.charges.generate`,
  `rentals.payments.register`, `rentals.payments.reverse`, `rentals.adjustments.approve`, `transfers.approve`,
  `owners.bank.read`, `audit.read`, …). Lista completa em `business-rules.md` §1.
- Cada endpoint declara `[RequirePermission("...")]` (política dinâmica). As permissões efetivas vão no JWT como claim
  compacta; alterações de perfil exigem novo login ou expiram em até 15 min.
- **Escopo de dados** (ex.: corretor vê apenas leads/negociações atribuídos) é aplicado nas consultas da camada Application,
  nunca apenas no frontend.

## 4. Persistência

- MySQL 8.4, `utf8mb4_0900_ai_ci`, servidor em UTC.
- Provedor: `MySql.EntityFrameworkCore` 10.0.x (Oracle; ver `planning.md` R1).
- Migrations versionadas em `Infrastructure/Persistence/Migrations`; aplicação automática **somente** em desenvolvimento
  (`Database:AutoMigrate`); em produção via comando explícito `dotnet AltumMorada.API.dll --migrate [--seed]`
  (no Compose: `docker compose run --rm api --migrate --seed`) precedido de backup.
- Interceptores de `SaveChanges`: `CreatedAt/UpdatedAt/CreatedById/UpdatedById`, incremento de `Version`, auditoria.
- Bloqueio pessimista com `FromSql($"SELECT ... FOR UPDATE")` dentro de transação explícita.
- Retry limitado para deadlock (1213) e lock wait timeout (1205) apenas em operações idempotentes ou reexecutáveis por inteiro.
- Propriedades marcadas com `[NotVersioned]` (contadores de login, último acesso) não incrementam `Version`, para que
  logins simultâneos não gerem conflito de concorrência em edições administrativas.

### Resultado do spike do provedor Oracle (Fase 2)

| Recurso | Resultado | Como usamos |
|---|---|---|
| `DECIMAL(18,2)`, `DATETIME(6)` UTC, enums string, JSON | OK | Convenções globais no `AppDbContext` (conversor UTC força `Kind=Utc`) |
| `DateOnly` ↔ `DATE` | Leitura falha sem conversor | `DateOnlyConverter` (DateOnly ↔ DateTime) aplicado por convenção |
| `DateOnly.AddDays` em LINQ | Não traduz | Calcular limites em C# antes da consulta; `Year`/`Month` traduzem |
| Coluna gerada `stored: true` | Flag ignorada (gera `VIRTUAL`) | Aceito: índice único sobre coluna VIRTUAL funciona no MySQL 8.4 |
| `CHECK` (3819), duplicidade (1062) | OK | Mapeados para 422/409 no `ApiExceptionHandler` |
| Token de concorrência, `ExecuteUpdate` | OK | `IVersioned.Version` |
| `FOR UPDATE` / `SKIP LOCKED` via `FromSql` | OK | Login, troca de senha, refresh; roleta e cobranças nas próximas fases |
| `EnableRetryOnFailure` | Disponível | Não habilitado globalmente (incompatível com transações explícitas sem `ExecutionStrategy`) |

## 5. Armazenamento de arquivos

- `IFileStorage` com implementação `LocalDiskFileStorage` (singleton; raiz em `Storage:Root`, variável `STORAGE_ROOT` no
  Docker = `/data/storage`; em desenvolvimento `storage/` na raiz do repositório). `Resolve` recusa caminhos fora da raiz.
- Nome físico: `{yyyy}/{MM}/{hex aleatório}{ext}` — nunca o nome enviado pelo usuário (este fica só em `OriginalFileName`).
- Validação de imagens (`ImageInspector`, Fase 4): assinatura binária + leitura do cabeçalho (PNG `IHDR`, JPEG `SOFn`,
  WebP `VP8/VP8L/VP8X`) para obter tipo e dimensões; extensão enviada deve coincidir com o tipo detectado; tamanho e
  quantidade limitados por `SystemSettings["uploads.limits"]`; SHA-256 armazenado e usado contra duplicidade.
  Sem reprocessamento (ver ADR).
- Ordem de gravação: arquivo salvo **antes** da transação e removido se o `SaveChanges` falhar; na exclusão, o arquivo é
  removido **depois** do commit (falha nessa remoção só gera log — arquivo órfão, nunca registro sem arquivo).
- Download somente pela API: imagens em `GET /api/properties/{id}/images/{imageId}/content` (escopo do imóvel aplicado),
  com `X-Content-Type-Options: nosniff`, `Cache-Control: private` e `Content-Security-Policy: default-src 'none'`;
  documentos (Fase 7) em `GET /api/documents/{id}/content` com `Content-Disposition: attachment`, `Cache-Control:
  private, no-store` e CSP `default-src 'none'; sandbox`. Documentos validados pelo `DocumentInspector` (assinatura de
  PDF/JPG/PNG/WebP + extensão coerente). No frontend, `apiDownload` baixa como `Blob` (com renovação de sessão em 401)
  e `saveBlob` salva com o nome do `Content-Disposition`.
  O Nginx **não** serve o diretório de storage.

## 6. Frontend

- Vite + React + TypeScript (strict, sem `any` indiscriminado), Tailwind 4, shadcn/ui, Lucide.
- React Router em modo SPA com rotas protegidas por sessão e por permissão (apenas UX; o backend decide).
- TanStack Query para todos os dados do servidor; chaves por feature; invalidação após mutações.
- React Hook Form + Zod; os esquemas espelham as validações do backend, que continuam sendo a fonte da verdade.
- Cliente HTTP (`fetch`) com `credentials: 'include'`, envio de `X-CSRF-Token`, refresh automático único em `401`
  (fila de requisições aguardando) e mapeamento de `ProblemDetails` para erros de formulário.
- Datas exibidas em `America/Sao_Paulo` com `Intl.DateTimeFormat`; moeda `pt-BR`/`BRL`.
- Estados obrigatórios em toda página: carregando (skeleton), vazio, erro (com nova tentativa) e sucesso (toast).

### Design system (Fase 3)

| Peça | Onde | Uso |
|---|---|---|
| Tokens de cor e tipografia | `src/index.css` | Direção "corporativo moderno" (2026-12-09): fundo `#f6f7f9`, cartões brancos com borda e sombra sutis (`components/ui/card.tsx`), azul-marinho `--primary` como única cor de marca; `--success`/`--destructive`/`--warning` só indicam situação; `--chart-1…5` = série da carteira. Fonte Public Sans (`@fontsource-variable/public-sans`, servida localmente por causa da CSP) |
| Layout | `layouts/AppLayout.tsx`, `components/layout/` | Barra lateral branca recolhível (ícones no desktop pela borda ou Ctrl+B, gaveta no celular) com o menu do usuário no rodapé; cabeçalho só no celular (abre a gaveta) |
| Navegação | `app/navigation.ts` | Itens com permissão exigida; **só módulos implementados** aparecem (sem itens "em breve"). `alerts` liga o item a códigos de alerta do dashboard; `navBadge` soma as contagens e mostra o contador com a severidade mais alta |
| Guardas de rota | `app/RequireAuth.tsx`, `app/RequirePermission.tsx` | Sessão, troca de senha obrigatória e permissão (UX; o backend responde 403) |
| Tabela | `components/data/DataTable.tsx` | Paginação no servidor, skeleton, vazio, erro com nova tentativa, opacidade ao recarregar |
| Filtros | `components/data/SearchInput.tsx`, `hooks/use-debounced-value.ts` | Busca com atraso; filtros e página na URL (recarregar/compartilhar mantém a visão) |
| Formulários | `components/form/FormField.tsx`, `field-a11y.ts`, `lib/form-errors.ts` | Rótulo, ajuda, erro ligado por `aria-describedby`; erros 400 do backend aplicados nos campos |
| Confirmação | `components/feedback/ConfirmDialog.tsx` | Ações sensíveis; fica aberto durante a execução e mostra o erro do servidor |
| Estados | `components/feedback/States.tsx` | Loader, vazio, erro, acesso negado |
| Página | `components/page/PageHeader.tsx` | Título, descrição e ações |

Acréscimos da Fase 4:

| Peça | Onde | Uso |
|---|---|---|
| Utilitários BR | `lib/brazil.ts`, `lib/format.ts` | CPF/CNPJ, UF, CEP, decimal pt-BR (`parseDecimal`), moeda, percentual, datas civis |
| Endereço | `features/shared/address.ts`, `components/form/AddressFields.tsx` | Esquema e campos reutilizados por imóvel, proprietário e cliente |
| Enums de imóveis | `features/shared/real-estate.ts` | Tipos, situações, transições permitidas e rótulos (espelham o domínio) |
| Abas | `components/ui/tabs.tsx` | Detalhe do imóvel (`/imoveis/:id?aba=…`, aba na URL) |
| Upload | `services/http.ts` (corpo `FormData`) | Galeria: um arquivo por requisição, envio sequencial |

Acréscimos da Fase 5:

| Peça | Onde | Uso |
|---|---|---|
| Comercial | `features/commercial/{schemas,api,hooks}.ts` | Enums, transições (espelham o domínio), DTOs, conversão horário de Brasília ↔ UTC |
| Componentes | `features/commercial/components/` | Badges, `QrCode` (SVG via `uqr`), `ReasonDialog`, seletores de oferta/cliente, diálogos de lead, negociação, proposta e visita, `VisitList` |
| Kanban | `pages/leads/LeadsPage.tsx` | Arrastar e soltar nativo (HTML5) + menu "Mover para" acessível por teclado |
| Telas de presença | `pages/presence/` | Fora do `AppLayout`: QR para TV da recepção (renova 30 s antes de vencer) e confirmação no celular |
| Relógio | `hooks/use-now.ts` | Instante atual com intervalo, mantendo a renderização pura |

Regras: páginas de módulo carregadas sob demanda (`lazy` no router); formulários de edição carregam o detalhe com
`refetchOnWindowFocus: false` e enviam `version` — em 409 o formulário recarrega os dados e avisa o usuário.
Senhas temporárias ficam só no estado do diálogo que as exibe (nunca no cache de consultas).

## 7. Observabilidade e operação

- Logs estruturados JSON para stdout (coletados pelo Docker); `CorrelationId` por requisição; sem senhas, tokens,
  documentos completos ou dados bancários.
- Health checks: `/api/health/live` (processo) e `/api/health/ready` (MySQL + storage gravável).
- Auditoria funcional em tabela própria (`AuditLogs`), separada dos logs técnicos.

## 8. Estratégia de testes

| Tipo | Ferramentas | Escopo |
|---|---|---|
| Unitários | xUnit v3 | Regras de domínio e cálculos: cobrança, pró-rata, multa/juros, imputação, saldo, reajuste, participação, repasse, roleta (algoritmo de fila), hashing/tokens, avaliação de permissões |
| Integração | xUnit v3 + `WebApplicationFactory` + **MySQL real** | Endpoints com auth/CSRF, migrations, constraints/índices únicos, transações, `FOR UPDATE`, concorrência (N requisições paralelas na roleta e na geração de cobranças) |
| Frontend | Vitest + Testing Library (Fase 3+) | Componentes críticos e formulários |
| Segurança | xUnit v3 (`Security/EndpointAuthorizationTests`) | Todo endpoint exige permissão, salvo exceções revisadas (`docs/security.md`) |
| E2E (Fase 8) | Node ≥ 22 sem dependências (`tests/e2e/`) | Stack implantado pelo Nginx em HTTPS: fluxos dos critérios 1–12, restauração (13) e uso simultâneo (14) |

Banco para integração: se `ALTUM_TEST_MYSQL` estiver definida (connection string de um servidor descartável), cada
execução cria um banco `altum_test_<id>`, aplica migrations e o remove ao final; caso contrário, `Testcontainers.MySql`
sobe um `mysql:8.4.9` temporário (exige Docker). Banco em memória/SQLite **não** é usado. O relógio é um
`FakeTimeProvider` compartilhado; testes que o avançam ficam numa coleção sem paralelismo.
Os testes rodam no **Microsoft.Testing.Platform** (`global.json`), exigido pelo SDK do .NET 10 para `dotnet test`.

## 9. Decisões registradas (ADR resumido)

| Data | Decisão | Alternativas descartadas |
|---|---|---|
| 2026-12-09 | Redesign "corporativo moderno" (direção 09 da tela de design): barra lateral branca com contadores, usuário no rodapé, Início com abas de indicadores por área, lista "Requer atenção", carteira em rosca e agenda | Manter o visual da Fase 3 (sidebar azul-marinho, blocos de indicadores por seção); direções editoriais ou escuras (menos corporativas) |
| 2026-12-09 | Contadores do menu derivados dos alertas do `GET /api/dashboard` (mesma consulta do Início, cache compartilhado) | Endpoint próprio de contadores (mais uma consulta por página sem ganho; os alertas já respeitam permissão e escopo) |
| 2026-12-05 | .NET 10 LTS + EF Core 10 + provedor Oracle | Pomelo (sem EF 10); .NET 11 (STS); .NET 8/EF 9 (fim de suporte) |
| 2026-12-05 | Monólito modular, mesma origem via Nginx | Microsserviços; SPA em origem separada com CORS |
| 2026-12-05 | Tokens em cookies HttpOnly + CSRF double-submit | Tokens em `localStorage` (expostos a XSS) |
| 2026-12-05 | Casos de uso como classes simples, sem MediatR/repositório genérico | MediatR, Repository<T> |
| 2026-12-05 | Itens de cobrança em tabela + alocação de pagamentos | Colunas fixas por encargo (não rastreiam o que foi recebido de cada parte) |
| 2026-12-05 | Access token aceito **somente** do cookie `am_at` (cabeçalho `Authorization` ignorado) | Aceitar ambos (amplia superfície de ataque sem necessidade) |
| 2026-12-05 | Refresh com rotação, revogação da família em reuso e janela de 20 s para abas concorrentes (`auth.refresh_concurrent`) | Rotação estrita (deslogaria usuários com várias abas) |
| 2026-12-05 | `SELECT … FOR UPDATE` na linha do usuário no login e na troca de senha | Sem bloqueio (logins simultâneos causavam deadlock 1213 entre FK S-lock e X-lock) |
| 2026-12-05 | `[NotVersioned]` para campos de login | Version em toda alteração (409 espúrio em logins concorrentes) |
| 2026-12-05 | Colunas geradas VIRTUAL para unicidade condicional | Triggers; STORED via SQL bruto em migration (o provedor ignora `stored`) |
| 2026-12-05 | Testes em Microsoft.Testing.Platform + xUnit v3; MySQL real (variável ou Testcontainers) | VSTest (não suportado pelo SDK 10); banco em memória |
| 2026-12-05 | Configuração do MySQL por argumentos de linha de comando no Compose | `.cnf` montado (ignorado pelo MySQL quando o arquivo é gravável por todos, caso do Windows) |
| 2026-12-05 | Filtros e paginação de listas na URL | Estado local (perdido ao recarregar, não compartilhável) |
| 2026-12-05 | Alteração de permissões de perfil vale na próxima renovação do access token (≤ 15 min) | Revalidar permissões no banco a cada requisição (custo; o `SessionValidator` já cobre usuário inativo e sessão revogada) |
| 2026-12-05 | Escopo de dados pela permissão `records.all` + `DataScope` na Application (fora do escopo → 404) | Escopo fixo por nome de perfil (quebra quando o admin ajusta perfis); filtro só no frontend |
| 2026-12-06 | Roleta: transação `READ COMMITTED` por lead, `FOR UPDATE` no estado + `SKIP LOCKED` no lead, UX no histórico; até 200 por disparo | `REPEATABLE READ` (snapshot impedia ver leads recém-atribuídos); fila em memória/Redis (perde estado; fora do escopo single-server) |
| 2026-12-06 | QR de presença: token aleatório de 5 min, só o hash no banco; token visível ao JS por não ser credencial | JWT assinado no QR (revogação difícil); token fixo do dia (fotografável) |
| 2026-12-06 | `LeadNotes` sem navegação a partir de `Lead` | Coleção no agregado (cada nota incrementaria a versão e geraria 409 para quem edita o lead) |
| 2026-12-06 | Corretor negocia/agenda em qualquer oferta publicada, vendo só dados de vitrine | Restringir aos imóveis atribuídos (impede atender cliente de outra carteira, prática comum) |
| 2026-12-06 | Sobreposição de visitas serializada por `FOR UPDATE` na linha do corretor em `Users` | Índice/constraint de intervalo (MySQL não tem exclusion constraint) |
| 2026-12-06 | Conversão em locação adiada para a Fase 6 (`negotiations.rental_conversion`) | Converter sem contrato (estado inconsistente) |
| 2026-12-06 | Fuso fixo `-03:00` no frontend para datetime-local ↔ UTC | Biblioteca de fusos (peso extra; Brasil sem horário de verão desde 2019, mesma premissa do backend) |
| 2026-12-06 | QR gerado no navegador com `uqr` (MIT, sem dependências) | Gerar PNG no servidor (mais uma dependência .NET e tráfego) |
| 2026-12-06 | Testes da roleta numa coleção sem paralelismo; demais testes nunca criam leads sem responsável | Banco por teste (lento com MySQL real) |
| 2026-12-06 | Código de contrato `CT-AAAA-NNNN` com o ano da criação e sequência única, sem reinício anual | Sequência por ano (`contract:2026`: uma linha nova por ano, criada sob concorrência) |
| 2026-12-06 | Operações financeiras de um contrato serializadas por `FOR UPDATE` na linha do contrato, sempre como primeiro bloqueio; consultas auxiliares antes de abrir a transação | Bloquear só a cobrança/repasse (dois repasses do contrato deduziam a mesma manutenção); ler antes do bloqueio dentro da transação (o snapshot do REPEATABLE READ escondia o que o concorrente confirmou) |
| 2026-12-06 | Índices únicos sobre colunas geradas como barreira final: cobrança ativa por competência, reajuste pendente por contrato, recebimento ativo por proprietário no repasse | Somente verificação na Application (corrida entre requisições paralelas) |
| 2026-12-06 | Prévia de encargos enviada de volta no pagamento; divergência no servidor → 409 `payments.late_changed` | Recalcular silenciosamente (o usuário confirmaria um valor diferente do exibido) |
| 2026-12-06 | Dispensa de multa/juros exige `rentals.payments.reverse` | Permissão própria (sem demanda no MVP; estorno e dispensa têm o mesmo peso financeiro) |
| 2026-12-06 | Estorno bloqueado enquanto o pagamento estiver em repasse ativo (calculado ou aprovado) | Bloquear só repasse aprovado/pago (o repasse calculado ficaria com valor já estornado) |
| 2026-12-06 | Contratos encerrados/rescindidos continuam cobráveis até a vigência efetiva; suspensos não geram cobrança | Cobrar só ativos (o último mês, proporcional, ficaria sem cobrança) |
| 2026-12-06 | 1º mês proporcional por dias corridos, vencendo no mês seguinte ao início | Cobrar mês cheio e compensar depois (mais ajustes manuais) |
| 2026-12-06 | Encerramento: data não futura; cancela cobranças futuras sem pagamento e reajustes pendentes (com pagamento ficam para tratamento manual) | Encerramento agendado (exigiria job); cancelar também as pagas (registro financeiro não se apaga) |
| 2026-12-06 | Reajuste aplicado só a partir da competência de vigência (`adjustments.not_yet_effective`) | Aplicar a qualquer momento (as cobranças de meses anteriores sairiam com o aluguel novo); aluguel por competência no cálculo (mais complexo, sem demanda) |
| 2026-12-06 | Ativação marca a oferta como Alugada só quando a transição é permitida; o contrato é ativado mesmo assim | Recusar a ativação (contrato assinado não pode esperar o estado da vitrine) |
| 2026-12-06 | Locadores precisam ser proprietários vigentes do imóvel; participação é instantâneo no contrato | Qualquer proprietário cadastrado (repasse a quem não é dono) |
| 2026-12-06 | Rascunho de contrato pode ser excluído fisicamente; origem (imóvel/oferta/negociação) imutável | Exclusão lógica (rascunho não tem registro financeiro); editar a origem (quebraria a conversão da negociação) |
| 2026-12-06 | Frontend: chave de idempotência por abertura do diálogo de pagamento; corretor padrão = usuário atual quando o do imóvel está inativo | Chave por clique (reenvio após erro de rede duplicaria); manter corretor inativo (400 na gravação) |
| 2026-12-06 | Anexos de garantia e alerta de vencimento no dashboard adiados para a Fase 7 (Documentos/Dashboard) | Upload próprio na Fase 6 (duplicaria o módulo de documentos) |
| 2026-12-05 | Endereço como tipo complexo do EF (`ComplexProperty`), colunas na própria tabela | Tabela `Addresses` compartilhada (joins e órfãos); owned type (chave sombra, semântica de entidade) |
| 2026-12-05 | Imagens validadas por assinatura + cabeçalho, sem reprocessamento | Decodificar/reencodar com biblioteca de imagem (dependência pesada, licença; servimos com `nosniff` + CSP restritiva) |
| 2026-12-05 | Upload de um arquivo por requisição | Multipart com vários arquivos (falha parcial difícil de reportar; limite de corpo maior) |
| 2026-12-05 | Sequências de código criadas pelo seed; `CodeGenerator` bloqueia antes de inserir | `INSERT IGNORE` + `SELECT … FOR UPDATE` (deadlock entre geradores concorrentes) |
| 2026-12-05 | Enums serializados como texto no JSON (`JsonStringEnumConverter`) | Números (contrato frágil entre front e back; enums já são texto no banco) |
| 2026-12-05 | Imóvel sem exclusão: fim de ciclo é `Inativo` (reativável para `EmCaptacao`) | Exclusão lógica (perderia o vínculo com ofertas/contratos/repasses das próximas fases) |
| 2026-12-05 | Alteração em coleção filha (oferta, imagem, vínculo) incrementa a `Version` do imóvel | Versão só na raiz alterada diretamente (edições concorrentes do agregado passariam sem conflito) |
| 2026-12-05 | Atribuição de corretores a imóveis exige `records.all` (Admin, Gerente, Assistente); `brokers.manage` fica para o cadastro de corretores | Nova permissão só para atribuição (granularidade sem demanda no MVP) |
| 2026-12-05 | Testes de integração da Fase 4 usam o perfil Gerente | Administrador (o teste do "último administrador" desativa os demais e causava 401 intermitente em paralelo) |
| 2026-12-06 | `GET /api/dashboard` exige só autenticação: cada seção é calculada apenas com a permissão do módulo (sem ela, `null`) e no escopo do usuário | Permissão `dashboard.read` (todo perfil teria, sem ganho); um endpoint por seção (várias requisições no carregamento) |
| 2026-12-06 | Relatórios: agregação diária no banco (`GROUP BY` na data) consolidada por mês na Application; visão mensal ≤ 24 meses, listas ≤ 366 dias e paginadas | `GROUP BY` ano/mês no SQL (tradução de `DateOnly.Year/Month` instável no provedor Oracle); período livre (consultas sem limite) |
| 2026-12-06 | Taxa de administração do relatório = a apurada nos repasses ativos, pela data do recebimento de origem | Recalcular pelo percentual do contrato (divergiria do que foi efetivamente retido no repasse) |
| 2026-12-06 | Documentos: exclusão lógica, arquivo mantido no storage; remoção só por quem enviou ou com `records.all` | Exclusão física (perde evidência de contrato/garantia; a auditoria apontaria para nada); qualquer usuário com `documents.write` |
| 2026-12-06 | Documento herda a autorização do registro de destino (permissão do módulo → 403; escopo → 404); download auditado (`DocumentDownloaded`) | Permissão só de documentos (corretor veria documentos de contratos fora da carteira); auditar só upload/remoção |
| 2026-12-06 | Documentos aceitos: PDF, JPG, PNG e WebP por assinatura binária + extensão coerente | Office/ZIP (macros e conteúdo ativo; validar exigiria biblioteca própria) |
| 2026-12-06 | Configurações com concorrência otimista: o cliente devolve o `updatedAt` lido; o servidor compara sob `FOR UPDATE` na chave → 409 `concurrency` | Última gravação vence (sobrescrita silenciosa); coluna de versão própria em `SystemSettings` |
| 2026-12-06 | Limite de upload configurável até 24 MB (Nginx `client_max_body_size 25m`) | Limite livre (acima de 25 MB o Nginx devolveria 413 sem mensagem de negócio) |
| 2026-12-06 | `GET /api/settings/company` aberto a usuários autenticados (cabeçalho de impressão do demonstrativo de repasse) | Exigir `settings.manage` (o operador financeiro não imprimiria com os dados da empresa) |
| 2026-12-06 | `Changes` da auditoria serializa enums como texto | Números (ilegíveis na consulta e frágeis se a ordem do enum mudar) |
| 2026-12-06 | Atividade recente do dashboard vem da auditoria, filtrada pelo escopo e sem login/logout/downloads | Tabela de eventos própria (duplicaria a auditoria) |
| 2026-12-06 | Item de menu/rota aceita lista de permissões (qualquer uma): "Relatórios" com `reports.financial` ou `reports.commercial` | Dois itens de menu (Relatórios financeiros/comerciais) |
| 2026-12-06 | Sessões e acesso do usuário saem do painel para `/conta` (menu do usuário) | Manter no painel (o painel passou a ser de indicadores) |
| 2026-12-06 | Cobertura de autorização verificada por teste que percorre todos os endpoints (lista explícita de exceções) | Revisão manual a cada fase (endpoint novo sem permissão passaria despercebido) |
| 2026-12-06 | Deadlock/espera de bloqueio (1213/1205) → 409 `transient`, sem repetição automática no servidor | Repetir a transação no servidor (exige reexecutar o caso de uso inteiro com o `DbContext` limpo; o bloqueio na ordem fixa já torna o caso raro); 500 genérico |
| 2026-12-06 | E2E em Node puro contra o stack implantado (API pelo Nginx), com validação da CSP no navegador via `npm run preview` | Playwright (dependência e download de navegadores; o comportamento de tela já é coberto por Vitest e validação manual); E2E só no `WebApplicationFactory` (não exercita Nginx, TLS, cookies `Secure` nem volumes) |
| 2026-12-06 | Backup: dump e `tar` dentro dos containers, arquivos retirados por `docker cp`; versões `.sh` e `.ps1` com o mesmo formato | Pipe do dump para o host (o PowerShell 5.1 corrompe binários em pipe); `mysqldump` no host (exigiria publicar a porta do MySQL) |
| 2026-12-06 | Restauração exige digitar o nome do projeto e confere SHA-256 e contagens do manifesto | Confirmação s/n (fácil de aceitar no ambiente errado); confiar no arquivo sem verificação |
| 2026-12-06 | `npm run preview` aplica os cabeçalhos lidos de `security-headers.conf` | Manter cópia da CSP no Vite (divergiria do Nginx) |
