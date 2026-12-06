# Altum Morada — Planejamento (Fase 1)

> Documento gerado na Fase 1 a partir de `docs/Altum_Morada_Prompt_Mestre_Claude_Code.md` e
> `docs/Altum_Morada_Documentacao_Tecnica.docx`. Data do diagnóstico: 2026-12-05.
> Decisões aprovadas devem ser movidas para `CLAUDE.md` e para o documento temático correspondente.

---

## 1. Diagnóstico do ambiente

### 1.1 Diretório

| Item | Situação |
|---|---|
| Conteúdo inicial | Apenas `docs/` com a especificação (prompt mestre + documentação técnica `.docx`). Nenhum código existente. |
| Controle de versão | O diretório **não** é um repositório Git. |
| Divergência na especificação | O `.docx` cita projetos `Imobiliaria.*` na seção 4, mas a árvore da seção 10 e o prompt mestre usam `AltumMorada.*`. **Adotado: `AltumMorada.*`.** |

### 1.2 Ferramentas instaladas (máquina de desenvolvimento, Windows 11 Pro)

| Ferramenta | Versão | Situação |
|---|---|---|
| .NET SDK | 10.0.404 (runtime 10.0.15, ASP.NET Core 10.0.15) | OK — .NET 10 LTS disponível |
| Node.js / npm | 26.13.1 / 11.20.0 | OK (Node 26 é a linha LTS atual) |
| MySQL Server (serviço Windows `MySQL84`) | 8.4.9 Community | **Em execução** — utilizável para desenvolvimento e testes de integração |
| Docker CLI / Compose | 29.9.3 / v5.7.0 | Instalados, porém o **daemon está parado** (`com.docker.service` Stopped) |
| WSL | — | **Com erro** (`Wsl/CallMsi/Install/REGDB_E_CLASSNOTREG`): WSL 2 não está registrado; o Docker Desktop (backend Linux) depende dele |
| Git / GitHub CLI | 2.56.1 / instalado | OK |
| Python / pandoc | — | Não instalados (não são necessários ao projeto) |
| Hardware | 12 threads, 32 GB RAM, ~229 GB livres em C: | Suficiente |

> **Atualização 2026-12-05:** WSL reinstalado (3.0.5, pacote antigo 2.5.9 da Store removido) e Docker Desktop
> iniciado com sucesso (Engine 29.9.3, backend Linux). Risco R2 resolvido.

**Consequência (situação original):** o Docker Compose não podia ser validado nesta máquina até o WSL 2 ser corrigido.
O desenvolvimento e os testes de integração podem prosseguir com o MySQL 8.4.9 local (instância real, não
banco em memória), mantendo o Compose como alvo de implantação.

---

## 2. Arquitetura proposta (resumo)

Detalhes em [`architecture.md`](architecture.md).

- **Monólito modular em camadas** (Domain → Application → Infrastructure → API), um único processo de API.
- **SPA React** servida como estático pelo **Nginx**, que também faz proxy reverso de `/api` para a API.
  Frontend e API ficam na **mesma origem** → cookies `SameSite=Strict`, sem CORS em produção.
- **MySQL 8.4** acessível somente pela rede interna do Compose.
- **Armazenamento local de arquivos** atrás da interface `IFileStorage`; downloads sempre passam pela API (autorização).
- Organização interna por **funcionalidade** (features) dentro de cada camada, não por tipo técnico.
- Sem MediatR, sem repositório genérico: serviços de aplicação por caso de uso usam o `DbContext` diretamente
  (o `DbContext` já é unidade de trabalho + repositório). Consultas complexas ficam em classes de consulta dedicadas.

---

## 3. Estrutura de projetos

```
Altum Morada/
├── backend/
│   ├── AltumMorada.slnx
│   ├── Directory.Build.props          # TFM, nullable, warnings como erro, analyzers
│   ├── Directory.Packages.props       # versões centralizadas (Central Package Management)
│   ├── src/
│   │   ├── AltumMorada.Domain/        # entidades, enums, value objects, regras puras
│   │   ├── AltumMorada.Application/   # casos de uso, DTOs, validadores, interfaces
│   │   ├── AltumMorada.Infrastructure/# EF Core, migrations, storage, auditoria, hashing
│   │   └── AltumMorada.API/           # endpoints, auth, middleware, OpenAPI, composição
│   └── tests/
│       ├── AltumMorada.UnitTests/
│       └── AltumMorada.IntegrationTests/
├── frontend/
│   └── src/
│       ├── app/          # roteador, providers, layout raiz
│       ├── components/   # ui/ (shadcn) + componentes compartilhados
│       ├── layouts/
│       ├── features/     # properties/, owners/, clients/, leads/, rentals/ ... (api, hooks, schemas, pages)
│       ├── pages/        # páginas transversais (login, dashboard, 404)
│       ├── services/     # cliente HTTP, tratamento de erros, CSRF
│       ├── hooks/ types/ schemas/ utils/
├── infrastructure/
│   ├── docker-compose.yml
│   ├── mysql/            # conf.d (utf8mb4, UTC), init opcional
│   ├── nginx/            # nginx.conf, certificados (não versionados)
│   └── scripts/          # backup/restore (.sh e .ps1)
├── docs/
├── storage/              # uploads e backups locais — NÃO versionar
├── .env.example
├── .gitignore
├── CLAUDE.md
└── README.md
```

---

## 4. Modelo inicial de dados

Detalhado em [`database.md`](database.md). Principais refinamentos em relação à lista da especificação:

| Mudança | Motivo |
|---|---|
| `+ Features` (catálogo) além de `PropertyFeatures` | Características configuráveis sem texto livre duplicado |
| `+ PropertyBrokers` | Imóvel possui corretores (captador/responsável) independentes das ofertas |
| `+ ClientInterests` | Cliente pode ter vários perfis de interesse |
| `+ LeadDistributionState` | Cursor persistido da roleta (linha única, bloqueada com `FOR UPDATE`) |
| `+ RentalChargeItems` | Composição da cobrança (aluguel, condomínio, IPTU, taxas, descontos, multa, juros) em linhas, em vez de colunas fixas |
| `+ RentalPaymentAllocations` | Saber quanto de cada item foi recebido → base correta para taxa de administração e repasse |
| `+ OwnerTransferItems` / `OwnerTransferDeductions` | Rastrear quais recebimentos compõem cada repasse e impedir repasse duplicado |
| `+ AdjustmentIndexes` | Índices de reajuste configuráveis (IPCA, IGP-M, …) sem percentuais inventados |
| `+ CodeSequences` | Códigos internos legíveis e sem colisão (ex.: `IM-000123`, `CT-2026-0001`) |
| `Proposals` sem cliente/imóvel/corretor próprios | Derivados da negociação → evita redundância e inconsistência |
| Corretores/funcionários = `Users` com dados de perfil (CRECI, cargo) | Todo corretor precisa de login (presença/QR); evita tabela 1:1 extra |

---

## 5. Decisões técnicas e compatibilidade de versões

Verificado em 2026-12-05 consultando NuGet e npm.

### 5.1 Backend

| Componente | Versão alvo | Observação |
|---|---|---|
| .NET / ASP.NET Core | **10.0 LTS** (SDK 10.0.404) | .NET 11 já foi lançado, mas é STS; o prompt pede LTS |
| EF Core | **10.0.x** (última: 10.0.15) | |
| Provedor MySQL | **`MySql.EntityFrameworkCore` 10.0.x (Oracle)** — 10.0.12 depende de EF Core 10.0.12 | **O Pomelo (`Pomelo.EntityFrameworkCore.MySql`) não tem versão para EF Core 10** (última: 9.0.0, nem prévia). EF Core 9 e .NET 8 já saíram/estão saindo de suporte. Ver risco R1. |
| Autenticação JWT | `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.x | |
| Hash de senha | `PasswordHasher<T>` de `Microsoft.Extensions.Identity.Core` (PBKDF2) | Sem adotar o ASP.NET Identity completo |
| OpenAPI | `Microsoft.AspNetCore.OpenApi` 10.0.x + `Swashbuckle.AspNetCore.SwaggerUI` 10.3.x | Swashbuckle 11 exige net11; 10.3.1 suporta net10 |
| Validação | `FluentValidation` 12.x (alvo net8.0, compatível) | Regras compostas e reutilizáveis na camada Application |
| Logs | `Microsoft.Extensions.Logging` com formatador JSON | Sem Serilog no MVP |
| Testes | xUnit v3, `Testcontainers.MySql` 4.17 (opcional) | Ver estratégia em `architecture.md` §8 |
| Tempo | `TimeProvider` (BCL) | Testável; timestamps UTC |

### 5.2 Frontend

| Componente | Última versão (npm) | Observação |
|---|---|---|
| React | 19.3.x | |
| Vite / create-vite | 8.4.x / 9.4.x | |
| TypeScript | 7.0.x | Compilador nativo novo — validar compatibilidade de ESLint/plugins no scaffold; recuar para a última 5.x/6.x se houver incompatibilidade |
| Tailwind CSS | 4.3.x | Configuração via CSS (`@theme`) |
| shadcn (CLI) | 4.24.x | Componentes copiados para `components/ui` |
| React Router | 8.5.x | Modo biblioteca (SPA), sem SSR |
| TanStack Query | 5.108.x | |
| React Hook Form / Zod / resolvers | 7.92 / 4.6 / 7.0 | |
| Lucide React | 1.88.x | |

As versões serão fixadas em `package.json`/`Directory.Packages.props` na Fase 2, após build bem-sucedido.

### 5.3 Infraestrutura

| Componente | Versão |
|---|---|
| Imagem MySQL | `mysql:8.4.9` (fixar patch) |
| Imagem API | `mcr.microsoft.com/dotnet/aspnet:10.0` (multi-stage com `sdk:10.0`) |
| Imagem web | `nginx:stable-alpine` com build do frontend em `node:26-alpine` |

### 5.4 Decisões de arquitetura adotadas (sujeitas a revisão)

1. **Cookies HttpOnly** para access token (15 min) e refresh token (rotação + detecção de reutilização).
   CSRF por *double-submit* (`am_csrf` legível + cabeçalho `X-CSRF-Token`) em métodos não seguros, além de `SameSite=Strict`.
2. **HTTPS também na rede local** (certificado de CA interna) — necessário para cookies `Secure`. Ver risco R3.
3. **Autorização por permissões** (`properties.write`, `rentals.payments.reverse`, …) agrupadas em perfis; escopo de dados
   (ex.: corretor vê só seus leads) aplicado na camada Application.
4. **Valores monetários** `DECIMAL(18,2)`; percentuais `DECIMAL(9,6)`; arredondamento `MidpointRounding.AwayFromZero`.
5. **Datas**: instantes em `DATETIME(6)` UTC; datas civis (vencimento, competência, vigência) em `DATE` (`DateOnly`).
6. **Unicidade condicional** (ex.: uma oferta ativa por finalidade, uma cobrança ativa por competência) via
   coluna gerada + índice único, pois o MySQL não tem índice parcial.
7. **Concorrência**: bloqueio pessimista (`SELECT … FOR UPDATE`) em operações críticas (roleta, geração de cobranças,
   pagamentos, repasses) + token de concorrência otimista (`Version`) em entidades editáveis.
8. **Exclusão lógica** (`DeletedAt`) em cadastros; **nenhuma exclusão** de registros financeiros (cancelamento/estorno).

---

## 6. Dependências necessárias

**Máquina de desenvolvimento:** .NET SDK 10 ✔, Node 26 ✔, MySQL 8.4 ✔, Git ✔, Docker Desktop + WSL 2 ✔ (corrigido em 2026-12-05).

**Servidor da imobiliária:** Docker Engine + Compose (Linux) ou Docker Desktop (Windows com WSL 2); DNS interno ou
`hosts` apontando o nome escolhido (ex.: `altum.local`); certificado TLS da CA interna; destino de backup fora do servidor.

**Pacotes:** ver §5. Nenhum serviço de nuvem é necessário para funcionar.

---

## 7. Plano de execução por fases

Cada fase termina com build + testes verdes e documentação atualizada. Não avançar com fluxos essenciais incompletos.

| Fase | Entregas | Critério de saída |
|---|---|---|
| **1 — Planejamento** *(concluída)* | Diagnóstico, arquitetura, modelo de dados, regras de negócio, plano de implantação, `CLAUDE.md`, `README.md`, `.gitignore`, `.env.example` | Documentos revisados e decisões pendentes (§9) respondidas |
| **2 — Fundação** *(concluída em 2026-12-05)* | **Spike do provedor Oracle** (R1); solução .NET com 6 projetos; CPM; `AppDbContext`; migrations iniciais (segurança + settings + sequências + auditoria); auth completa (login, refresh com rotação, logout, sessões, reset administrativo, rate limiting); seed de perfis/permissões/admin; scaffold do frontend (Vite+TS+Tailwind+shadcn+Router+Query); tela de login funcional; Docker Compose + Nginx; health checks | `dotnet build/test` e `npm run build` verdes; login E2E funcionando contra MySQL real; testes de auth/autorização |
| **3 — Design system** *(concluída em 2026-12-05)* | Tokens (cores, tipografia, espaçamentos), layout com sidebar/cabeçalho, navegação por permissão, componentes de tabela paginada no servidor, formulários, estados (loading/vazio/erro/sucesso), toasts, diálogos de confirmação, responsividade | Página de usuários (CRUD real) usando todos os componentes |
| **4 — Gestão imobiliária** *(concluída em 2026-12-05)* | Imóveis (+ códigos, características, corretores), galeria (upload validado, principal, ordenação), ofertas, proprietários (+ participação 100%), clientes (+ contatos, endereços, interesses, deduplicação), corretores/funcionários | Critérios de aceite 3 e 4 (parte de cadastro) |
| **5 — Comercial** *(concluída em 2026-12-06)* | Leads (tabela + Kanban), notas/histórico, negociações, visitas, propostas, roleta (presença, QR, fila, cursor, histórico), testes de concorrência da roleta | Critérios 4 (distribuição) e 5 |
| **6 — Locações** *(concluída em 2026-12-06)* | Contratos (+ partes, garantias, conversão de negociação), cobranças (geração revisável e idempotente), pagamentos (parciais, alocação, encargos, estorno), reajustes (proposta → aprovação → aplicação), repasses (cálculo, demonstrativo, baixa manual), ocorrências e manutenção | Critérios 6–8 com testes unitários e de integração, incluindo concorrência na geração de cobranças |
| **7 — Administração** *(concluída em 2026-12-06)* | Dashboard com agregações no banco, relatórios (previsto/vencido/recebido/repassado), documentos com download autorizado, consulta de auditoria, configurações | Critério 9 |
| **8 — Validação** *(concluída em 2026-12-06)* | Revisão de segurança (`docs/security.md`), testes E2E dos fluxos essenciais (`tests/e2e/`), backup + restauração testados em outro ambiente (outro projeto Docker com segredos e volumes próprios), documentação final, implantação local validada | Critérios 1, 13 e 14 (registro em `deployment.md` §10). Na implantação real: repetir a restauração na máquina de destino |

---

## 8. Riscos técnicos

| # | Risco | Impacto | Mitigação |
|---|---|---|---|
| R1 | **Provedor MySQL**: Pomelo não suporta EF Core 10; o provedor Oracle tem histórico de lacunas (tradução LINQ, `DateOnly`, estratégia de retry, convenções de migrations) | Alto | Spike no início da Fase 2: migrations, `DECIMAL`, `DateOnly`, colunas geradas, `FOR UPDATE` via SQL bruto, `CHECK`, retry em deadlock (1213). Plano B: manter .NET 10 e escrever SQL bruto nos pontos sem tradução; plano C (último caso): EF Core 9 + Pomelo 9 (fora de suporte — não recomendado) |
| R2 | ~~**Docker indisponível** nesta máquina (daemon parado, WSL 2 quebrado)~~ **Resolvido em 2026-12-05** | — | Desenvolver/testar com MySQL 8.4.9 local; reparar WSL (`wsl --install` como administrador) antes de validar o Compose na Fase 2 |
| R3 | **Cookies `Secure` exigem HTTPS**; rede local costuma usar HTTP | Alto (segurança) | Nginx com TLS de CA interna (ex.: `mkcert`/CA da empresa) e instalação do certificado raiz nas estações; flag `Auth__SecureCookies=false` permitida **apenas** em `localhost`/desenvolvimento |
| R4 | Corridas na roleta e na geração de cobranças | Alto | Linha de estado bloqueada com `FOR UPDATE`, índices únicos como última barreira, idempotência por chave de requisição, testes de concorrência contra MySQL real |
| R5 | Deadlocks/gap locks no `REPEATABLE READ` do InnoDB | Médio | Ordem fixa de bloqueio, transações curtas; 1213/1205 viram 409 `transient` para o usuário repetir (Fase 8; sem retry no servidor — ver ADR). Teste de carga com disputas: nenhum deadlock observado |
| R6 | Regras financeiras ambíguas (multa, juros, imputação, taxa de administração, pró-rata) | Alto | Defaults documentados em `business-rules.md` §6 e **confirmação do usuário** (§9) antes da Fase 6 |
| R7 | Ferramentas front muito recentes (TS 7, Vite 8, Router 8, Tailwind 4) | Baixo/Médio | Validar no scaffold; fixar versões; recuar TS se ESLint/plugins falharem |
| R8 | Fuso horário/`DateTime.Kind` | Médio | MySQL em UTC (`default-time-zone='+00:00'`), conversores EF forçando `Kind=Utc`, `TimeProvider`, apresentação em `America/Sao_Paulo` no frontend |
| R9 | Dados pessoais e bancários (LGPD) | Alto | Minimização, permissões específicas, mascaramento em logs/auditoria, backups protegidos |
| R10 | Escopo extenso para um MVP | Alto | Fases estritas; módulos secundários (ocorrências/manutenção) com fluxo mínimo útil |

---

## 9. Decisões (aprovadas em 2026-12-05)

Todos os padrões propostos abaixo foram **aprovados pelo usuário em 2026-12-05**. Alterações futuras devem ser registradas aqui e no ADR de `architecture.md`.

| # | Decisão | Padrão aprovado |
|---|---|---|
| D1 | Provedor MySQL para .NET 10 | ✔ `MySql.EntityFrameworkCore` (Oracle) 10.0.x, condicionado ao spike |
| D2 | HTTPS na rede local | ✔ Sim, com CA interna; HTTP só em desenvolvimento |
| D3 | Multa e juros de atraso | ✔ Configuráveis por contrato; padrão multa 10% sobre o valor vencido + juros simples de 1% a.m. *pro rata die*; calculados na data do pagamento e lançados como itens da cobrança após revisão |
| D4 | Imputação de pagamento parcial | ✔ Juros → multa → demais encargos (condomínio, IPTU, taxas) → aluguel (art. 354 do Código Civil para juros primeiro; ordem dos demais a confirmar) |
| D5 | Base da taxa de administração | ✔ Somente sobre aluguel efetivamente recebido (e multa/juros recebidos); condomínio e IPTU são repassados sem taxa |
| D6 | Modalidade de repasse | ✔ "Não garantido": repassa apenas o que foi recebido; sem adiantamento ao proprietário |
| D7 | Pró-rata no primeiro/último mês | ✔ Sim, por dias corridos do mês, gerado como item revisável |
| D8 | Disparo da roleta | ✔ Automático ao criar lead sem responsável e ao confirmar presença (se houver leads aguardando); também botão manual para gerente |
| D9 | Dados bancários de proprietários | ✔ Guardar banco/agência/conta/chave PIX com permissão específica, mascarados na UI, logs e auditoria; sem criptografia de coluna no MVP |
| D10 | Aprovação de reajuste | ✔ Quem aprova deve ser Gerente/Administrador e diferente de quem propôs |
| D11 | Inicializar repositório Git | ✔ `git init` local na Fase 2 (sem remoto, sem commits automáticos) |
| D12 | Nome do host interno | ✔ `altum.local` (configurável) |
