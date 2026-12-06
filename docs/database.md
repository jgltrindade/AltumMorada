# Altum Morada — Modelo de Dados

Status: **Fase 2** — tabelas de segurança, auditoria e configurações materializadas (migration `InitialSecurity`).
As demais tabelas serão criadas nas fases seguintes; divergências devem ser corrigidas aqui no mesmo incremento.

## 1. Convenções

| Tema | Convenção |
|---|---|
| Nomes | Tabelas em PascalCase plural (`RentalCharges`), colunas PascalCase; índices `IX_Tabela_Colunas`, únicos `UX_…`, checks `CK_…` |
| Chave primária | `Id BIGINT AUTO_INCREMENT` (interno). Identificadores expostos na API também são `Id`; códigos legíveis (`Code`) para usuários |
| Charset | `utf8mb4` / `utf8mb4_0900_ai_ci` |
| Dinheiro | `DECIMAL(18,2)`. Nunca `FLOAT/DOUBLE` |
| Percentual | `DECIMAL(9,6)` (ex.: `10.000000` = 10%); participação de proprietários `DECIMAL(7,4)` |
| Instantes | `DATETIME(6)` em **UTC** (`CreatedAt`, `PaidRegisteredAt`, …) |
| Datas civis | `DATE` (`DateOnly`, com conversor DateOnly ↔ DateTime exigido pelo provedor): vencimento, competência, vigência, data de pagamento informada |
| Competência | `DATE` sempre no dia 1 (`CK_…_Competence_FirstDay`) |
| Enums | `VARCHAR(40)` com o nome do valor (legível em SQL e estável a reordenação) |
| Auditoria de linha | `CreatedAt, CreatedById, UpdatedAt, UpdatedById` em entidades de negócio |
| Concorrência otimista | `Version INT` incrementado pelo interceptor em entidades editáveis concorrentes |
| Exclusão lógica | `DeletedAt DATETIME(6) NULL` + filtro global; usada em cadastros. Registros financeiros **nunca** são apagados |
| Unicidade condicional | Coluna gerada `…Key` (NULL quando a linha não deve competir) + índice único. O provedor gera a coluna como `VIRTUAL` (ignora `stored`); o índice único funciona normalmente |
| Chaves de texto | `Guid` como `CHAR(36)`; `string` sem tamanho explícito vira `VARCHAR(255)` |

## 2. Diagrama de relacionamentos (resumo)

```
Users ─< UserRoles >─ Roles ─< RolePermissions >─ Permissions
Users ─< RefreshTokens

Properties ─< PropertyImages
Properties ─< PropertyFeatures >─ Features
Properties ─< PropertyBrokers >─ Users
Properties ─< PropertyOffers ── Users (corretor responsável)
Properties ─< PropertyOwners >─ Owners

Clients ─< ClientContacts | ClientAddresses | ClientInterests

Leads ─< LeadNotes ;  Leads ── Users (responsável), Properties?, PropertyOffers?, Clients?
Leads ─ LeadDistributionHistory (1:0..1) ── Users
BrokerPresence (1 por corretor) ; QrTokens ; LeadDistributionState (linha única)

Negotiations ── Clients, Properties, PropertyOffers, Users, Leads?
Negotiations ─< Proposals ─< ProposalEvents
PropertyVisits ── Properties, Clients, Users, Negotiations?

RentalContracts ── Properties, PropertyOffers?, Negotiations?, Users (corretor), AdjustmentIndexes
RentalContracts ─< RentalContractParties ── Clients | Owners
RentalContracts ─< RentalGuarantees ─ Clients? (fiador)
RentalContracts ─< RentalCharges ─< RentalChargeItems
RentalCharges ─< RentalPayments ─< RentalPaymentAllocations >─ RentalChargeItems
RentalContracts ─< RentalAdjustments
Owners ─< OwnerTransfers ─< OwnerTransferItems >─ RentalPaymentAllocations
OwnerTransfers ─< OwnerTransferDeductions
RentalContracts ─< RentalOccurrences ; RentalContracts/Properties ─< MaintenanceRequests

Documents ── (exatamente um de) Properties | Owners | Clients | RentalContracts | Negotiations | RentalGuarantees | MaintenanceRequests
AuditLogs ; SystemSettings ; CodeSequences ; AdjustmentIndexes
```

## 3. Tabelas

Legenda: **PK** chave primária, **FK** chave estrangeira, **UX** índice único, **IX** índice, **CK** check.

### 3.1 Segurança

**Users** — usuários do sistema, incluindo corretores e funcionários.
`Id, Name, Email (UX), NormalizedEmail (UX), PasswordHash, MustChangePassword, Phone, Cpf NULL (UX), Creci NULL,
CreciState NULL, JobTitle, IsActive, DeactivatedAt, FailedLoginCount, LockoutUntil, LastLoginAt, Version, auditoria`.
Desativação lógica; nunca excluir usuários com histórico. Corretor = usuário com perfil Corretor.

**Roles** `Id, Name (UX), Description, IsSystem`. **Permissions** `Id, Code (UX), Description, Module`.
**UserRoles** `UserId FK, RoleId FK, PK(UserId, RoleId)`. **RolePermissions** `RoleId FK, PermissionId FK, PK composta`.

**RefreshTokens** `Id, UserId FK, FamilyId (GUID), TokenHash CHAR(64) (UX), CreatedAt, ExpiresAt, LastUsedAt,
RevokedAt, RevokedReason, ReplacedByTokenId FK NULL, UserAgent, IpAddress`. IX `(UserId, RevokedAt)`, IX `FamilyId`.

### 3.2 Imóveis

**Properties** — o bem físico.
`Id, Code (UX, ex. IM-000123), Title, Description TEXT, Type (Apartamento, Casa, Sobrado, Terreno, SalaComercial,
LojaComercial, Galpao, Cobertura, Kitnet, Rural, Outro), Status (EmCaptacao, Ativo, Indisponivel, Inativo),
Address* (Street, Number, Complement, District, City, State CHAR(2), ZipCode CHAR(8)), Latitude DECIMAL(9,6) NULL,
Longitude DECIMAL(9,6) NULL, TotalArea DECIMAL(10,2), PrivateArea DECIMAL(10,2), Bedrooms, Suites, Bathrooms,
ParkingSpaces, Floor NULL, IsFurnished, AcceptsPets, CondoFeeReference DECIMAL(18,2) NULL, IptuAnnualReference NULL,
Notes, Version, DeletedAt, auditoria`.
UX `Code`, IX `(Status, Type)`. CK quartos/suítes/banheiros/vagas ≥ 0 (`CK_Properties_Counts`), `Suites ≤ Bedrooms`
(`CK_Properties_Suites`), áreas e valores de referência ≥ 0 (`CK_Properties_Values`).
*Implementado na Fase 4 (migration `RealEstate`).* `Address*` é um tipo complexo do EF (`ComplexProperty`), mapeado nas
colunas `Street, Number, Complement, District, City, State, ZipCode` de cada tabela que o usa. Imóveis não são excluídos
(fim de ciclo = `Inativo`); `DeletedAt` existe apenas por padrão da entidade auditável.

**PropertyImages** `Id, PropertyId FK, StorageKey (UX), OriginalFileName, ContentType, SizeBytes, Sha256, Width, Height,
SortOrder, IsMain, Caption, CreatedAt, CreatedById`. IX `(PropertyId, SortOrder)`. CK tamanho e dimensões > 0.
Unicidade da imagem principal (agregado `Property`) e do SHA-256 por imóvel (caso de uso de upload) garantidas sob
bloqueio do imóvel (`SELECT … FOR UPDATE`). A coluna gerada `MainKey` prevista no planejamento foi dispensada: com ela,
trocar a principal dependeria da ordem dos `UPDATE`s emitidos pelo EF (o MySQL verifica o índice único linha a linha).

**Features** (catálogo) `Id, Name (UX), Category (Lazer, Seguranca, Infraestrutura, Interno, Outro), IsActive`.
**PropertyFeatures** `PropertyId FK, FeatureId FK, PK composta`.

**PropertyBrokers** `Id, PropertyId FK, BrokerId FK→Users, Role (Captador, Responsavel), StartDate, EndDate NULL`.
IX `(BrokerId, EndDate)` (escopo do corretor). CK `EndDate ≥ StartDate`.

**PropertyOffers** — condição comercial.
`Id, PropertyId FK, Purpose (Venda, Locacao), Price DECIMAL(18,2), Status (Rascunho, Disponivel, Reservada, Suspensa,
Vendida, Alugada, Encerrada), Conditions TEXT, AcceptsFinancing NULL, AcceptsExchange NULL, PublishedAt, StartDate,
EndDate NULL, ResponsibleBrokerId FK→Users, Version, auditoria`.
Coluna gerada `OpenKey = IF(Status IN ('Rascunho','Disponivel','Reservada','Suspensa'), Purpose, NULL)` +
**UX (PropertyId, OpenKey)** → no máximo uma oferta em aberto por finalidade por imóvel; histórico de ofertas encerradas preservado.
CK `Price > 0`, CK `EndDate ≥ StartDate`. IX `(Status, Purpose)`, IX `ResponsibleBrokerId`.
`ResponsibleBrokerId` é opcional (oferta pode ficar sem responsável).

### 3.3 Proprietários

**Owners** `Id, PersonType (Fisica, Juridica), Name, TradeName NULL, Document (CPF/CNPJ só dígitos), StateRegistration NULL,
BirthDate NULL, Email, Phone, WhatsApp, Address*, BankName, BankBranch, BankAccount, BankAccountType, PixKey, Notes,
Version, DeletedAt, auditoria`. Coluna gerada `DocumentKey = IF(DeletedAt IS NULL, Document, NULL)` + **UX** →
documento único entre não excluídos. IX `Document`, IX `Name`.
Dados bancários: leitura exige `owners.bank.read`; mascarados em logs e auditoria.

**PropertyOwners** `Id, PropertyId FK, OwnerId FK, SharePercent DECIMAL(7,4) NULL, StartDate, EndDate NULL`.
Regra: entre os vínculos vigentes de um imóvel, se **todos** tiverem percentual, a soma deve ser exatamente 100,0000.
Validação na Application dentro de transação com bloqueio do imóvel. CK `SharePercent IS NULL OR (SharePercent > 0 AND
SharePercent <= 100)`, CK `EndDate ≥ StartDate`. IX `(OwnerId, EndDate)`. Alterar o percentual de um vínculo vigente
encerra o vínculo e abre outro (histórico de titularidade).

### 3.4 Clientes

**Clients** `Id, PersonType, Name, TradeName NULL, Document NULL, BirthDate NULL,
IsBuyer, IsTenant, IsGuarantor, IsInvestor, Notes, Version, DeletedAt, auditoria`. `DocumentKey` gerada + **UX**
(mesmo padrão de `Owners`). IX `Name`, IX `CreatedById` (escopo do corretor na Fase 4).
Deduplicação: documento único; aviso (não bloqueio) para mesmo e-mail/telefone normalizado.

**ClientContacts** `Id, ClientId FK, Type (Telefone, WhatsApp, Email), Value, NormalizedValue (IX), IsPrimary, Label`.
**ClientAddresses** `Id, ClientId FK, Type (Residencial, Comercial, Correspondencia), Address*, IsPrimary`.
**ClientInterests** `Id, ClientId FK, Purpose (Compra, Locacao), PropertyTypes (JSON), Cities/Districts (JSON),
PriceMin, PriceMax, BedroomsMin, ParkingMin, Notes, IsActive`. CK `PriceMin ≤ PriceMax`, valores ≥ 0.
Contatos, endereços e interesses são substituídos em bloco ao salvar o cliente (agregado `Client`).

### 3.5 Comercial

**Leads** `Id, Name, Phone, Email, NormalizedPhone (IX), Source (Site, Portal, Indicacao, Telefone, WhatsApp, Placa,
Redes, Presencial, Outro), Interest (Compra, Locacao), DesiredRegion, PriceMin, PriceMax, PropertyId FK NULL,
ClientId FK NULL, Stage (Novo, EmContato, VisitaAgendada, Proposta, Ganho, Perdido), StageChangedAt, LostReason,
AssignedBrokerId FK NULL, AssignedAt NULL, AssignmentMode (RoundRobin, Manual) NULL, Version, DeletedAt, auditoria`.
A oferta negociada fica na negociação (não no lead).
IX `(AssignedBrokerId, Stage)`, **IX `(AssignedBrokerId, CreatedAt, Id)`** para "mais antigo sem responsável".

**LeadNotes** `Id, LeadId FK, Kind (Nota, Ligacao, Mensagem, MudancaEtapa, Atribuicao), Content, CreatedAt, CreatedById`.
IX `(LeadId, CreatedAt)`. Sem navegação a partir do lead: registrar nota não incrementa `Leads.Version` (não gera 409
para quem está editando o lead).

**BrokerPresence** — uma linha por corretor.
`BrokerId PK/FK→Users, QueuePosition BIGINT, ConfirmedAt, ExpiresAt, LastRenewedAt`. IX `(ExpiresAt, QueuePosition)`.

**QrTokens** `Id, TokenHash CHAR(64) (UX), IssuedAt, ExpiresAt, IssuedById`. IX `ExpiresAt`. Só o hash SHA-256 é
gravado; tokens vencidos há mais de 1 dia são apagados na emissão seguinte.

**LeadDistributionState** — linha única (`Id = 1`).
`Id, LastAssignedQueuePosition BIGINT, NextQueuePosition BIGINT, UpdatedAt`. Bloqueada com `FOR UPDATE` em toda
distribuição e confirmação de presença (serializa a roleta).

**LeadDistributionHistory** `Id, LeadId FK (**UX** — um lead nunca é distribuído duas vezes pela roleta), BrokerId FK,
QueuePosition, DistributedAt, Trigger (LeadCriado, PresencaConfirmada, Manual), RequestId`.

**Negotiations** `Id, Code (UX), ClientId FK, PropertyId FK, OfferId FK, BrokerId FK, LeadId FK NULL,
Type (Compra, Venda, Locacao), TargetAmount, Status (Aberta, EmAndamento, Proposta, Ganha, Perdida, Cancelada),
OpenedAt, ClosedAt, ClosedAmount, LostReason, Notes, Version, auditoria`. IX `(BrokerId, Status)`, IX `(OfferId, Status)`.

**PropertyVisits** `Id, PropertyId FK, ClientId FK, BrokerId FK, NegotiationId FK NULL, LeadId FK NULL,
ScheduledStart DATETIME(6) UTC, ScheduledEnd, Status (Agendada, Confirmada, Realizada, Cancelada, NaoCompareceu),
Result, Feedback, Notes, Version, auditoria`. IX `(BrokerId, ScheduledStart)`, IX `(PropertyId, ScheduledStart)`.
Sobreposição do mesmo corretor é impedida na aplicação com `SELECT … FOR UPDATE` na linha do corretor em `Users`
(serializa os agendamentos dele).

**Proposals** `Id, NegotiationId FK, Amount, Conditions TEXT, PaymentMethod (AVista, Financiamento, FGTS, Permuta,
Parcelado, Outro), ValidUntil DATE, Status (Rascunho, Enviada, ContraProposta, Aceita, Recusada, Expirada, Cancelada),
Version, auditoria`. Cliente, imóvel e corretor vêm da negociação. Coluna gerada
`AcceptedKey = IF(Status='Aceita', NegotiationId, NULL)` + UX → no máximo uma proposta aceita por negociação.

**ProposalEvents** `Id, ProposalId FK, FromStatus, ToStatus, Amount NULL, Comment, CreatedAt, CreatedById`.

### 3.6 Locação

> Criadas na migration `20261206130410_Rentals` (Fase 6). Relações para usuários com `Restrict`; enums como texto.

**AdjustmentIndexes** `Id, Code (UX: IPCA, IGPM, INPC, IVAR, FIXO…), Name, Description, IsActive`. Sem valores — percentuais
são informados em cada reajuste.

**RentalContracts** `Id, Code (UX, ex. CT-2026-0001), PropertyId FK, OfferId FK NULL, NegotiationId FK NULL, BrokerId FK,
StartDate, EndDate, InitialRent, CurrentRent, DueDay TINYINT (1–28, CK), AdjustmentIndexId FK, AdjustmentPeriodMonths
(1–120), NextAdjustmentDate, LateFeePercent, InterestPercentMonthly, AdminFeePercent, ProRata BOOL,
TenantPaysCondo BOOL, TenantPaysIptu BOOL, CondoAmount NULL, IptuMonthlyAmount NULL, Status (EmElaboracao,
AguardandoAssinatura, Ativo, Suspenso, Encerrado, Rescindido), SignedAt, ActivatedAt, TerminatedAt, TerminationReason,
Notes, Version, auditoria`.
CK `EndDate > StartDate`, `DueDay` 1–28, `InitialRent > 0 AND CurrentRent > 0`, percentuais 0–100, condomínio/IPTU ≥ 0.
IX `(PropertyId, Status)`, IX `(BrokerId, Status)`, IX `(Status, NextAdjustmentDate)` (lista de reajustes pendentes).
Geração de cobranças, estornos, reajustes, cálculo de repasses e deduções de manutenção serializam por `FOR UPDATE` na
linha do contrato (sempre o primeiro bloqueio da transação); pagamentos e itens avulsos, pela linha da cobrança. **Sobreposição**: ao ativar/agendar, bloquear o imóvel (`SELECT … FROM Properties WHERE Id=? FOR UPDATE`) e recusar se houver
contrato `AguardandoAssinatura/Ativo/Suspenso` do mesmo imóvel com período interceptando.

**RentalContractParties** `Id, ContractId FK, Role (Locador, Locatario, Fiador, Procurador), ClientId FK NULL,
OwnerId FK NULL, SharePercent DECIMAL(7,4) NULL (participação no repasse, só Locador), IsPrimary, StartDate, EndDate NULL`.
CK exatamente um de `ClientId/OwnerId`; `Role='Locador'` ⇒ `OwnerId NOT NULL`. A participação do contrato é um
**instantâneo** do vínculo de propriedade no momento da assinatura — preserva o histórico mesmo que o imóvel mude de dono.

**RentalGuarantees** `Id, ContractId FK, Type (Caucao, Fiador, SeguroFianca, TituloCapitalizacao, SemGarantia),
Amount NULL, GuarantorClientId FK NULL, Insurer, PolicyNumber, ValidFrom, ValidTo NULL, Status (Vigente, Vencida,
Devolvida, Executada, Cancelada), Notes, auditoria`.

**RentalOccurrences** `Id, ContractId FK, Type (Notificacao, Reclamacao, Vistoria, Acordo, Outro), Description,
OccurredOn, Status (Aberta, Resolvida, Cancelada), ResponsibleUserId, Resolution, auditoria`. IX `(ContractId, OccurredOn)`.

**MaintenanceRequests** `Id, Code (UX), ContractId FK NULL, PropertyId FK, RequestedByType (Locatario, Proprietario,
Imobiliaria), RequesterName, Title, Description, Priority (Baixa, Media, Alta, Urgente), ResponsibleUserId FK NULL,
Status (Aberta, EmAnalise, Aprovada, EmExecucao, Concluida, Cancelada), CostAmount NULL, ChargeTo (Proprietario,
Locatario, Imobiliaria) NULL, CompletedAt, Version, auditoria`. Código `MN-NNNNNN`. CK `CostAmount >= 0`.
IX `(Status, Priority)`, IX `(PropertyId, Status)`.
`MaintenanceRequestEvents` `Id, RequestId FK, FromStatus, ToStatus, Comment, CreatedAt, CreatedById` (histórico).

### 3.7 Financeiro

**RentalCharges** — obrigação de uma competência.
`Id, ContractId FK, Competence DATE, DueDate DATE, Status (Pendente, ParcialmentePaga, Paga, Cancelada),
TotalAmount DECIMAL(18,2), PaidAmount DECIMAL(18,2), IssuedAt, GenerationBatchId, InterestAccruedUntil DATE NULL (até onde
os juros já foram cobrados), CancelledAt, CancelledById,
CancelReason, Version, auditoria`.
Coluna gerada `ActiveKey = IF(Status <> 'Cancelada', Competence, NULL)` + **UX (ContractId, ActiveKey)** → impede
duplicidade de contrato+competência (cobrança cancelada pode ser reemitida).
"Vencida" **não** é persistido: é derivado (`Status IN (Pendente, ParcialmentePaga) AND DueDate < hoje(America/Sao_Paulo)`)
para não depender de job. `TotalAmount` e `PaidAmount` são desnormalizações mantidas na mesma transação que itens e
pagamentos (para dashboard e relatórios eficientes); CK `TotalAmount > 0 AND PaidAmount >= 0 AND PaidAmount <= TotalAmount`,
CK `DAY(Competence) = 1`. IX `(Status, DueDate)`, IX `(Competence, Status)`.

**RentalChargeItems** `Id, ChargeId FK, Type (Aluguel, AluguelProRata, Condominio, Iptu, TaxaExtra, Desconto, Multa,
Juros, Ajuste), Description, Amount DECIMAL(18,2) (desconto negativo), Beneficiary (Proprietario, Imobiliaria, Terceiro),
AdminFeeApplies BOOL, SortOrder, CreatedAt, CreatedById`. UX `(ChargeId, SortOrder)`; CK `Amount <> 0`.

**RentalPayments** — append-only.
`Id, ChargeId FK, Kind (Pagamento, Estorno), PaymentDate DATE, Amount DECIMAL(18,2) (> 0), Method (Pix, Boleto,
Transferencia, Dinheiro, Cheque, Cartao, Outro), Reference, Notes, ReversesPaymentId FK NULL (**UX** — no máximo um
estorno por pagamento), ReversalReason, IdempotencyKey (UX), LateChargesWaived BOOL, WaiverReason, CreatedAt, CreatedById`.
CK `Kind=Pagamento ⇔ ReversesPaymentId IS NULL`. IX `(PaymentDate)`.
Nunca há `UPDATE`/`DELETE` em pagamentos efetivados.

**RentalPaymentAllocations** `Id, PaymentId FK, ChargeItemId FK, Amount DECIMAL(18,2)` (negativo para estornos, espelhando
a alocação original). Soma por item ≤ valor do item. UX `(PaymentId, ChargeItemId)`; CK `Amount <> 0`.

**RentalAdjustments** `Id, ContractId FK, AdjustmentIndexId FK, BaseDate, ReferencePeriod (texto, ex. "12 meses até 10/2026"),
Percent DECIMAL(9,6), Source (texto obrigatório: fonte oficial e data da consulta), PreviousRent, NewRent,
EffectiveCompetence DATE, Status (Proposto, Aprovado, Aplicado, Rejeitado, Cancelado), ProposedById, ProposedAt,
ApprovedById, ApprovedAt, AppliedAt, DecidedById, RejectionReason, Version`.
CK `ApprovedById <> ProposedById` (quando aprovado), CK `PreviousRent > 0 AND NewRent > 0`. Coluna gerada
`PendingKey = IF(Status IN (Proposto, Aprovado), ContractId, NULL)` + **UX** → no máximo um reajuste pendente por contrato.

**OwnerTransfers** — demonstrativo de repasse.
`Id, Code (UX, `RP-NNNNNN`), OwnerId FK, ContractId FK, PeriodStart, PeriodEnd, GrossAmount, AdminFeeAmount, DeductionsAmount,
NetAmount, Status (Calculado, Aprovado, Pago, Cancelado), BeneficiarySnapshot (JSON mascarado: nome, banco, conta final),
ApprovedById, ApprovedAt, PaidAt, PaymentReference, CancelledAt, CancelReason, Version, auditoria`.
CK `NetAmount = GrossAmount - AdminFeeAmount - DeductionsAmount`, todos ≥ 0. IX `(OwnerId, Status)`, IX `(ContractId, Status)`.

**OwnerTransferItems** `Id, TransferId FK, AllocationId FK→RentalPaymentAllocations, OwnerId, SharePercent, GrossAmount,
AdminFeeAmount, Released BOOL` (marcado ao cancelar o repasse). Coluna gerada `ActiveKey = IF(Released = 0, AllocationId, NULL)`
+ **UX (ActiveKey, OwnerId)** → um mesmo recebimento não é repassado duas vezes ao mesmo proprietário.

**OwnerTransferDeductions** `Id, TransferId FK, Type (Manutencao, Iptu, Condominio, Outro), Description, Amount,
MaintenanceRequestId FK NULL, AuthorizedById, AuthorizedAt`. CK `Amount > 0`. Uma manutenção não é deduzida em dois repasses
ativos (validado na Application sob o bloqueio do contrato).

### 3.8 Transversal

**Documents** `Id, Title, Category (Contrato, Identificacao, Comprovante, Matricula, Laudo, Vistoria, Apolice, Outro),
StorageKey, OriginalFileName, ContentType, SizeBytes, Sha256, PropertyId NULL, OwnerId NULL, ClientId NULL,
RentalContractId NULL, NegotiationId NULL, RentalGuaranteeId NULL, MaintenanceRequestId NULL (todas FK),
DeletedAt, DeletedById, auditoria`. Criada na migration `Documents` (Fase 7). CK `CK_Documents_Target`: exatamente uma
das FKs preenchida; CK `CK_Documents_Size`: `SizeBytes > 0`; UX `UX_Documents_StorageKey`; índice em cada FK de destino.
`Sha256` CHAR(64) (duplicidade verificada por registro na Application). Exclusão só lógica.

**AuditLogs** `Id, OccurredAt, UserId NULL, UserName, Action (Create, Update, Delete, Login, Logout, PaymentRegistered,
PaymentReversed, AdjustmentApproved, TransferApproved, …), EntityType, EntityId, Summary, Changes JSON (antes/depois,
campos sensíveis mascarados), IpAddress, CorrelationId`. IX `(EntityType, EntityId)`, IX `(OccurredAt)`, IX `(UserId, OccurredAt)`.
Somente inserção; sem endpoint de alteração.

**SystemSettings** `Key (PK), Value JSON, UpdatedAt, UpdatedById` — ex.: `company.profile`, `presence.validityHours` (5),
`presence.qrTtlMinutes` (5), `presence.publicBaseUrl`, `rentals.defaults` (multa, juros, taxa de administração),
`uploads.limits`. `company.profile` (Fase 7): `{ name, legalName, cnpj, creci, phone, email, address }`. Alterações
pela tela de configurações bloqueiam a linha da chave (`FOR UPDATE`) e comparam `UpdatedAt` (concorrência otimista).

**CodeSequences** `Name (PK: property, negotiation, contract, transfer, maintenance), NextValue BIGINT` (o contrato usa o ano
da criação só no texto do código; a sequência não reinicia) — incrementado com `FOR UPDATE`.
As sequências fixas (`Sequences.All`) são criadas pelo seed; o `CodeGenerator` bloqueia a linha antes de qualquer
`INSERT` (inserir primeiro causava deadlock entre geradores concorrentes).

## 4. Regras de integridade garantidas pelo banco

| Regra | Mecanismo |
|---|---|
| Uma cobrança ativa por contrato+competência | UX `(ContractId, ActiveKey)` |
| Lead distribuído pela roleta uma única vez | UX `LeadDistributionHistory.LeadId` |
| Um estorno por pagamento | UX `RentalPayments.ReversesPaymentId` |
| Pagamento não duplicado por reenvio | UX `RentalPayments.IdempotencyKey` |
| Recebimento não repassado duas vezes | UX `OwnerTransferItems (ActiveKey, OwnerId)` |
| Um reajuste pendente por contrato | UX `RentalAdjustments.PendingKey` |
| Competência sempre no dia 1 | CK `RentalCharges` |
| Repasse: líquido = bruto − taxa − deduções ≥ 0 | CK `OwnerTransfers` |
| Uma oferta em aberto por finalidade | UX `(PropertyId, OpenKey)` |
| Uma foto principal por imóvel | Agregado `Property` sob `FOR UPDATE` no imóvel |
| Documento único de proprietário/cliente (não excluídos) | UX `DocumentKey` |
| Código de imóvel único | UX `Properties.Code` |
| Uma proposta aceita por negociação | UX `AcceptedKey` |
| Pago ≤ total | CK em `RentalCharges` |
| Valores e percentuais válidos | CKs diversos |

Regras que dependem de intervalos (sobreposição de contratos) ou de somatórios entre linhas (100% de participação)
são validadas na Application sob bloqueio pessimista.

## 5. Spike do provedor (Fase 2) — concluído

Todos os pontos foram validados contra MySQL 8.4.9 (resultado detalhado em `architecture.md` §4). Restrições que
afetam a modelagem:
- Colunas geradas são `VIRTUAL` (o provedor ignora `stored: true`); índices únicos sobre elas funcionam.
- `DateOnly` exige conversor; `DateOnly.AddDays` não é traduzido em LINQ — calcular limites antes da consulta.
- `FOR UPDATE`/`SKIP LOCKED` via `FromSql` em transação explícita funcionam; `CHECK` gera erro 3819 e duplicidade 1062.
