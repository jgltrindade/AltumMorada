# ALTUM MORADA — PROMPT MESTRE PARA CLAUDE CODE

## 1. PAPEL

Atue como arquiteto de software e desenvolvedor Full Stack Sênior, com experiência em C#, ASP.NET Core, React, TypeScript, MySQL, Entity Framework Core, arquitetura de aplicações empresariais, segurança, UX/UI e sistemas imobiliários.

Seu objetivo é projetar e implementar o **Altum Morada**, um sistema profissional de gestão imobiliária para uma única empresa privada que atua com compra, venda e locação.

Não entregue apenas protótipos visuais. Construa uma aplicação funcional, com frontend, backend, banco de dados, regras de negócio, testes e documentação.

Trabalhe no diretório atual. Antes de modificar arquivos existentes, inspecione-os.

---

## 2. VISÃO DO PRODUTO

O Altum Morada centraliza:
- Gestão de imóveis e ofertas de venda/locação.
- Proprietários e coproprietários.
- Clientes e interessados.
- Corretores e funcionários.
- Leads e CRM.
- Distribuição Round-Robin de leads.
- Negociações, visitas e propostas.
- Contratos de locação.
- Cobranças, recebimentos, reajustes e repasses.
- Documentos, auditoria e relatórios.

É uma instalação **single-company**, hospedada em servidor local da imobiliária e acessada por múltiplos usuários através da rede local.

A roleta de leads permanece como funcionalidade secundária do CRM. O foco principal é gestão de imóveis e administração de locações.

Não implementar multi-tenancy ou arquitetura SaaS neste MVP.

---

## 3. STACK OBRIGATÓRIA

### Frontend
- React
- TypeScript
- Vite
- Tailwind CSS
- shadcn/ui
- Lucide React
- React Router
- TanStack Query
- React Hook Form
- Zod

### Backend
- C#
- ASP.NET Core Web API
- .NET 10 LTS, se compatível com os pacotes selecionados
- Entity Framework Core
- MySQL 8.4 LTS
- JWT e Refresh Tokens
- Swagger / OpenAPI

### Infraestrutura
- Docker Compose
- Nginx ou proxy reverso equivalente
- Volumes persistentes
- Armazenamento local de arquivos
- Scripts de backup e restauração

Não utilizar Supabase, Firebase, BaaS, banco em nuvem ou armazenamento em nuvem como requisito de funcionamento.

Confirme compatibilidade entre versões do .NET, EF Core e provedor MySQL antes de fixar pacotes.

---

## 4. ARQUITETURA

Organize o backend em:
- `AltumMorada.Domain`
- `AltumMorada.Application`
- `AltumMorada.Infrastructure`
- `AltumMorada.API`

Crie projetos de testes:
- `AltumMorada.UnitTests`
- `AltumMorada.IntegrationTests`

Frontend em projeto separado.

Responsabilidades:
- Domain: entidades, enums e regras fundamentais.
- Application: casos de uso, DTOs, validações e interfaces.
- Infrastructure: persistência, MySQL, armazenamento local e auditoria.
- API: endpoints, autenticação, autorização, middleware e composição.
- Frontend: páginas, features, layouts, componentes, serviços HTTP e validações.

Evite abstrações sem benefício claro. Não concentre regras de negócio em controllers. Não use repositórios genéricos indiscriminadamente.

---

## 5. IDENTIDADE VISUAL

Crie uma interface premium, moderna e profissional, com identidade própria para a marca **Altum Morada**.

Direção visual:
- Base clara.
- Azul-marinho como cor institucional.
- Branco e cinzas neutros.
- Verde para estados positivos.
- Vermelho para alertas e atrasos.
- Tipografia moderna.
- Sidebar lateral.
- Cabeçalho superior.
- Cards discretos.
- Tabelas bem organizadas.
- Ícones Lucide.
- Espaçamento consistente.
- Animações sutis.
- Layout responsivo.

Não reproduza exatamente um produto existente. Evite aparência genérica de template.

Todas as páginas devem ter estados de carregamento, vazio, erro e sucesso. Botões devem executar ações reais. Não use dados estáticos para simular operações que deveriam consultar a API.

---

## 6. AUTENTICAÇÃO E PERMISSÕES

Implemente:
- Login por e-mail e senha.
- Hash seguro de senhas.
- JWT de curta duração.
- Refresh Tokens com rotação e revogação.
- Logout.
- Gestão de sessões.
- Redefinição administrativa segura de senha.

Avalie cookies HttpOnly, Secure e SameSite, com proteção CSRF apropriada. Não exponha tokens desnecessariamente ao JavaScript.

Perfis iniciais:

**Administrador**
Acesso completo, usuários, permissões, configurações e todos os módulos.

**Gerente**
Gestão operacional, imóveis, clientes, corretores, leads, negociações, contratos e indicadores.

**Corretor**
Leads atribuídos, clientes vinculados, imóveis atribuídos, negociações, visitas e observações.

**Assistente**
Cadastros e atividades administrativas autorizadas.

A autorização deve ser verificada no backend em todos os endpoints. A interface pode ocultar opções, mas isso não substitui autorização real.

---

## 7. BANCO DE DADOS

Use MySQL 8.4 LTS e EF Core com provedor compatível.

Crie migrations versionadas. Utilize:
- Chaves primárias e estrangeiras.
- Índices adequados.
- Constraints.
- Transações em operações críticas.
- DECIMAL para valores monetários.
- Exclusão lógica quando necessária para preservar histórico.

Defina semântica consistente para datas: timestamps em UTC e apresentação no fuso `America/Sao_Paulo`.

Entidades iniciais:

Segurança:
- Users
- Roles
- Permissions
- UserRoles
- RolePermissions
- RefreshTokens

Imóveis:
- Properties
- PropertyImages
- PropertyFeatures
- PropertyOffers

Proprietários:
- Owners
- PropertyOwners

Clientes:
- Clients
- ClientAddresses
- ClientContacts

Comercial:
- Leads
- LeadNotes
- Negotiations
- PropertyVisits
- Proposals
- BrokerPresence
- QrTokens
- LeadDistributionHistory

Locação:
- RentalContracts
- RentalContractParties
- RentalGuarantees
- RentalOccurrences
- MaintenanceRequests

Financeiro:
- RentalCharges
- RentalPayments
- RentalAdjustments
- OwnerTransfers

Transversal:
- Documents
- AuditLogs
- SystemSettings

Refine o modelo quando necessário, evitando redundância. Documente decisões e relacionamentos em `docs/database.md`.

---

## 8. DASHBOARD

Exiba dados reais:
- Total de imóveis.
- Disponíveis para venda e locação.
- Reservados, vendidos e alugados.
- Leads recebidos e pendentes.
- Negociações e propostas.
- Contratos ativos e próximos do vencimento.
- Cobranças a vencer e atrasadas.
- Valores recebidos e repasses pendentes.
- Atividades recentes.
- Próximas visitas.
- Alertas operacionais.

Todos os indicadores devem vir da API e respeitar permissões. Use consultas eficientes, filtros e agregações no banco.

---

## 9. GESTÃO DE IMÓVEIS

CRUD completo com:
- Código interno automático.
- Título e descrição.
- Tipo de imóvel.
- Endereço completo.
- CEP, bairro, cidade e estado.
- Coordenadas opcionais.
- Área total e privativa.
- Quartos, suítes, banheiros e vagas.
- Andar, mobiliado e aceita animais.
- Características adicionais.
- Proprietários.
- Corretores.
- Imagens e documentos.

### Separação entre imóvel e oferta

O imóvel representa o bem físico. A oferta representa a condição comercial.

Um imóvel pode ter simultaneamente:
- Oferta de venda.
- Oferta de locação.

Cada oferta possui finalidade, preço, status, condições, datas e corretor responsável.

Não duplique o cadastro físico do imóvel para permitir venda e locação.

Diferencie status do imóvel e status da oferta.

Implemente galeria com múltiplas imagens, foto principal, ordenação, exclusão e armazenamento local. Validar tipo, tamanho e conteúdo dos arquivos; gerar nomes físicos seguros.

---

## 10. PROPRIETÁRIOS E CLIENTES

Proprietários:
- Pessoa física ou jurídica.
- CPF/CNPJ.
- Contatos e endereço.
- Documentos.
- Imóveis vinculados.
- Participação percentual.

Um imóvel pode ter vários proprietários e um proprietário pode ter vários imóveis. Quando a composição estiver definida, validar soma de participação igual a 100%.

Clientes:
- Pessoa física ou jurídica.
- Nome/razão social.
- CPF/CNPJ.
- Telefone, WhatsApp e e-mail.
- Endereço.
- Perfil comprador/locatário.
- Observações e histórico.

Evite cadastros duplicados. Um cliente pode participar de várias negociações e possuir mais de um perfil de interesse.

---

## 11. CORRETORES E FUNCIONÁRIOS

Permita cadastro, edição, ativação/desativação, perfil, contatos e CRECI quando aplicável.

Preserve histórico de usuários desativados. Não exclua registros com atividades comerciais ou financeiras vinculadas.

---

## 12. CRM E ROLETAS DE LEADS

Lead:
- Nome e contato.
- Origem.
- Interesse.
- Região desejada.
- Faixa de preço.
- Imóvel opcional.
- Etapa.
- Responsável.
- Histórico e observações.

Etapas:
1. Novo.
2. Em contato.
3. Visita agendada.
4. Proposta.
5. Ganho.
6. Perdido.

Criar Kanban e tabela com filtros e pesquisa.

### Round-Robin

Manter as regras:
1. Fila contínua e persistida.
2. Distribuir o lead elegível mais antigo sem responsável.
3. Somente corretores com presença válida participam.
4. Presença válida por cinco horas.
5. QR Code renovado a cada cinco minutos.
6. Apenas token vigente confirma presença.
7. Renovação de presença válida não altera posição.
8. Retorno após expiração entra no final da fila.
9. Corretores expirados são ignorados.
10. Não distribuir o mesmo lead duas vezes.

Implementar no backend, com transação e mecanismos de concorrência adequados ao MySQL. Persistir cursor e histórico. Proteger contra requisições repetidas e corrida entre usuários.

O QR Code deve utilizar URL configurável e acessível na rede local.

---

## 13. NEGOCIAÇÕES, VISITAS E PROPOSTAS

Negociação:
- Cliente.
- Imóvel e oferta.
- Corretor.
- Tipo: compra, venda ou locação.
- Valor pretendido.
- Status.
- Datas e observações.

Visita:
- Imóvel.
- Cliente.
- Corretor.
- Data e horário.
- Status.
- Resultado e observações.

Proposta:
- Negociação.
- Cliente.
- Imóvel.
- Corretor.
- Valor.
- Condições.
- Forma pretendida de pagamento.
- Validade.
- Status e histórico.

Conversões em venda ou contrato devem exigir validação dos dados obrigatórios.

---

## 14. LOCAÇÕES — MÓDULO PRIORITÁRIO

### Contratos

Registrar:
- Código.
- Imóvel/oferta.
- Proprietários.
- Locatários.
- Corretor.
- Início e término.
- Valor inicial.
- Dia de vencimento.
- Índice e periodicidade de reajuste.
- Multa e juros.
- Garantia.
- Taxa de administração.
- Responsabilidades por encargos.
- Status.

Status: em elaboração, aguardando assinatura, ativo, suspenso, encerrado e rescindido.

Permitir múltiplos locatários e proprietários. Preservar histórico de partes. Impedir sobreposição de contratos ativos incompatíveis para a mesma unidade/oferta.

### Cobranças

Gerar obrigações por competência com:
- Aluguel.
- Condomínio.
- IPTU.
- Taxas.
- Descontos.
- Multa.
- Juros.
- Total.
- Vencimento.
- Status.

A geração deve ser explícita, revisável e idempotente. Criar constraint que impeça duplicidade de contrato e competência.

### Pagamentos

Permitir pagamentos parciais e integrais. Uma cobrança pode ter vários pagamentos.

Registrar data, valor, forma, referência e observação.

Calcular saldo. Estados: pendente, parcialmente pago, pago, vencido e cancelado.

Não apagar pagamento efetivado. Implementar estorno rastreável. Não aceitar valor acima do saldo sem regra explícita de crédito/adiantamento.

### Reajustes

Suportar IPCA, IGP-M e índices configuráveis. Não inventar percentuais ou dados.

No MVP, permitir informar índice/percentual manualmente, registrar fonte e exigir aprovação antes de aplicar.

Guardar data-base, percentual, valor anterior, novo valor, histórico e responsável.

### Repasses

Calcular valor disponível considerando recebimentos, participação de proprietários, taxa de administração e deduções autorizadas.

Gerar demonstrativo com valor bruto, deduções, líquido, beneficiário e status.

Não permitir repasse superior ao saldo disponível. Não realizar transferência bancária automática no MVP.

### Garantias, ocorrências e manutenção

Registrar caução, fiador, seguro-fiança e outras modalidades, com documentos e vigência.

Permitir ocorrências e solicitações de manutenção com contrato, imóvel, solicitante, descrição, prioridade, responsável, status, anexos e histórico.

---

## 15. DOCUMENTOS, RELATÓRIOS E AUDITORIA

Documentos podem ser vinculados a imóveis, proprietários, clientes, contratos e negociações.

Guardar arquivos no disco local e metadados no banco. Proteger download por autorização; não expor diretórios sensíveis diretamente pelo servidor web.

Relatórios:
- Recebimentos por período.
- Inadimplência.
- Contratos ativos e vencendo.
- Reajustes.
- Repasses pendentes e realizados.
- Receita bruta de aluguel.
- Taxas de administração.

Diferenciar valores previstos, vencidos, recebidos e repassados.

Auditar operações importantes: alterações de imóveis e preços, contratos, clientes, leads, pagamentos, estornos e repasses.

Aplicar princípios da LGPD. Não registrar senhas, tokens ou dados bancários completos nos logs.

---

## 16. INFRAESTRUTURA LOCAL

Docker Compose deverá orquestrar API, frontend/proxy e MySQL.

Requisitos:
- MySQL acessível somente pela API.
- Volumes persistentes para banco e arquivos.
- Variáveis de ambiente.
- `.env.example` sem segredos.
- Scripts de backup e restauração.
- Health checks.
- Logs.
- Configuração de endereço interno.
- Documentação para servidor Windows ou Linux.

A aplicação deverá funcionar na rede local sem internet, exceto integrações futuras que dependam explicitamente de serviços externos.

Não versionar diretórios de dados, backups ou uploads.

---

## 17. TESTES

Criar testes unitários para:
- Autenticação e autorização.
- Round-Robin.
- Cálculo de cobranças.
- Pagamentos parciais.
- Multas e juros.
- Reajustes.
- Participação de proprietários.
- Repasses.

Criar testes de integração usando MySQL real ou instância descartável compatível. Banco em memória não substitui testes de transações, locks, índices e constraints do MySQL.

Testar concorrência na distribuição de leads e geração de cobranças.

Não declarar funcionalidade concluída sem testes e build bem-sucedidos.

---

## 18. DOCUMENTAÇÃO

Criar e manter:
- `README.md`
- `CLAUDE.md`
- `docs/architecture.md`
- `docs/database.md`
- `docs/business-rules.md`
- `docs/deployment.md`

O README deve explicar requisitos, instalação, configuração, execução, migrations, seed, usuários de demonstração, testes, backup e restauração.

O `CLAUDE.md` deve registrar instruções permanentes: arquitetura, convenções, comandos, padrões, decisões e cuidados com dados.

---

## 19. PLANO DE IMPLEMENTAÇÃO

Execute incrementalmente:

**Fase 1 — Planejamento**
- Inspecionar diretório e ambiente.
- Definir arquitetura e modelo de dados.
- Identificar dependências e riscos.
- Criar documentação inicial.

**Fase 2 — Fundação**
- Solução .NET.
- Frontend React.
- MySQL.
- Docker Compose.
- Migrations.
- Autenticação e permissões.

**Fase 3 — Design system**
- Identidade visual.
- Layout.
- Navegação.
- Componentes.
- Responsividade.

**Fase 4 — Gestão imobiliária**
- Imóveis.
- Imagens.
- Ofertas.
- Proprietários.
- Clientes.
- Corretores.

**Fase 5 — Comercial**
- Leads.
- Kanban.
- Notas.
- Negociações.
- Visitas.
- Propostas.
- Roleta.

**Fase 6 — Locações**
- Contratos.
- Partes.
- Garantias.
- Cobranças.
- Pagamentos.
- Reajustes.
- Repasses.
- Ocorrências.

**Fase 7 — Administração**
- Dashboard.
- Relatórios.
- Documentos.
- Auditoria.
- Configurações.

**Fase 8 — Validação**
- Testes.
- Correções.
- Segurança.
- Backup e restauração.
- Documentação.
- Implantação local.

Valide cada fase antes de avançar.

---

## 20. REGRAS DE EXECUÇÃO

1. Inspecione antes de alterar.
2. Não sobrescreva código existente sem justificativa.
3. Trabalhe em incrementos pequenos e verificáveis.
4. Não crie botões ou fluxos sem funcionalidade.
5. Não substitua integração real por dados estáticos.
6. Não use `any` indiscriminadamente no TypeScript.
7. Não concentre regras de negócio em controllers.
8. Não coloque regras críticas exclusivamente no frontend.
9. Não exponha credenciais.
10. Não faça alterações destrutivas no banco sem validação.
11. Use migrations versionadas.
12. Preserve histórico financeiro.
13. Use transações em operações críticas.
14. Documente decisões relevantes.
15. Mantenha build e testes funcionando.
16. Evite dependências e abstrações desnecessárias.
17. Pergunte somente quando uma ambiguidade puder alterar significativamente arquitetura ou regra de negócio.
18. Não avance para novos módulos enquanto os fluxos essenciais da fase atual estiverem incompletos.

---

## 21. CRITÉRIOS DE ACEITAÇÃO

O MVP deverá permitir:
1. Inicializar ambiente local.
2. Autenticar usuários e aplicar permissões.
3. Cadastrar imóveis, ofertas, proprietários e imagens.
4. Cadastrar clientes e corretores.
5. Criar e distribuir leads.
6. Registrar negociações, visitas e propostas.
7. Criar contratos de locação.
8. Gerar cobranças sem duplicidade.
9. Registrar pagamentos parciais e integrais.
10. Calcular reajustes com dados aprovados.
11. Calcular e registrar repasses.
12. Consultar dashboard, relatórios e históricos.
13. Executar backup e restauração.
14. Operar com vários usuários simultaneamente.

Todos os fluxos devem utilizar API e MySQL reais.

---

## 22. PRIMEIRA AÇÃO

Comece inspecionando o diretório atual e o ambiente disponível.

**Não implemente toda a aplicação imediatamente.**

Apresente primeiro:
1. Diagnóstico do ambiente.
2. Arquitetura proposta.
3. Estrutura de projetos.
4. Modelo inicial de dados.
5. Decisões técnicas e compatibilidade de versões.
6. Dependências necessárias.
7. Plano de execução por fases.
8. Riscos técnicos e pontos que exigem decisão.

Depois, crie os documentos de planejamento e inicie somente a Fase 1.

O resultado esperado é um sistema imobiliário profissional, com identidade premium da marca **Altum Morada**, frontend React, backend C#/.NET, MySQL, execução local e regras de negócio confiáveis.

**PRIORIDADE MÁXIMA:** gestão de imóveis, contratos de locação e integridade financeira. O produto deve ser realmente utilizável, não apenas visualmente convincente.
