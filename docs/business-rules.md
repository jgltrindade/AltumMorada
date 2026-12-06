# Altum Morada — Regras de Negócio

Status: **aprovado em 2026-12-05**. Itens marcados **[Dn — aprovada]** correspondem às decisões de `planning.md` §9.
Toda regra aqui é aplicada no **backend**; o frontend apenas antecipa validações para UX.

## 1. Perfis e permissões

| Permissão | Admin | Gerente | Corretor | Assistente |
|---|:-:|:-:|:-:|:-:|
| `users.manage`, `roles.manage`, `settings.manage` | ✔ | | | |
| `users.read` (lista de corretores/funcionários) | ✔ | ✔ | | ✔ |
| `brokers.manage` (cadastro de corretores, ativação) | ✔ | ✔ | | |
| `records.all` (acesso a todos os registros, sem escopo de atribuição; exigido para atribuir corretores a imóveis) | ✔ | ✔ | | ✔ |
| `properties.read` | ✔ | ✔ | atribuídos¹ | ✔ |
| `properties.write`, `offers.write`, `properties.images.write` | ✔ | ✔ | atribuídos¹ | ✔ |
| `owners.read` / `owners.write` | ✔ | ✔ | leitura restrita² | ✔ |
| `owners.bank.read` | ✔ | ✔ | | |
| `clients.read` / `clients.write` | ✔ | ✔ | vinculados³ | ✔ |
| `leads.read` / `leads.write` | ✔ | ✔ | atribuídos | ✔ |
| `leads.assign` (atribuição manual, disparo da roleta) | ✔ | ✔ | | |
| `presence.qr.display` (tela do QR) | ✔ | ✔ | | ✔ |
| `presence.confirm` | | | ✔ | |
| `negotiations.*`, `visits.*`, `proposals.*` | ✔ | ✔ | próprias | leitura |
| `rentals.contracts.read` | ✔ | ✔ | próprios | ✔ |
| `rentals.contracts.write` | ✔ | ✔ | | ✔ |
| `rentals.contracts.activate` / `terminate` | ✔ | ✔ | | |
| `rentals.charges.generate` / `rentals.charges.cancel` | ✔ | ✔ | | geração ✔ / cancelar ✘ |
| `rentals.payments.register` | ✔ | ✔ | | ✔ |
| `rentals.payments.reverse` | ✔ | ✔ | | |
| `rentals.adjustments.propose` / `approve` | ✔ | ✔ | | propor ✔ |
| `transfers.calculate` / `approve` / `markPaid` | ✔ | ✔ | | calcular ✔ |
| `maintenance.*`, `occurrences.*` | ✔ | ✔ | leitura (próprios) | ✔ |
| `documents.read` / `documents.write` | ✔ | ✔ | entidades acessíveis | ✔ |
| `reports.financial` | ✔ | ✔ | | |
| `reports.commercial` | ✔ | ✔ | próprios | |
| `audit.read` | ✔ | ✔ (sem segurança) | | |

¹ Imóveis em que o corretor está em `PropertyBrokers` vigente ou é responsável por uma oferta.
² Nome e contato dos proprietários dos imóveis atribuídos; sem documento completo nem dados bancários.
³ Clientes cadastrados pelo próprio corretor ou ligados aos seus leads, negociações ou visitas (Fase 5); contratos
  entram na Fase 6.

O escopo é aplicado na Application (`DataScope`): quem não tem `records.all` só enxerga os registros atribuídos;
um registro fora do escopo responde **404** (não revela a existência).

A matriz é o *seed* inicial; o administrador pode ajustar permissões dos perfis (exceto remover `users.manage` do último administrador ativo).

## 2. Usuários, corretores e funcionários

- E-mail único (normalizado). Senha: mínimo 10 caracteres; hash PBKDF2 (`PasswordHasher`). Nunca armazenar ou registrar senha.
- Login bloqueado por 15 min após 5 falhas consecutivas; mensagem genérica.
- Desativar ≠ excluir: usuário desativado não loga, sai da roleta, mantém histórico. Exclusão física só sem nenhum vínculo.
- O último administrador ativo não pode ser desativado nem perder o perfil.
- CRECI obrigatório para perfil Corretor (número + UF).

## 3. Imóveis e ofertas

- Código interno automático e imutável (`IM-000001`), via `CodeSequences`.
- **Status do imóvel** (situação cadastral/física): `EmCaptacao` → `Ativo` ↔ `Indisponivel` → `Inativo`.
- **Status da oferta** (condição comercial): `Rascunho` → `Disponivel` ↔ `Reservada`/`Suspensa` → `Vendida`/`Alugada`/`Encerrada`.
- Um imóvel pode ter, ao mesmo tempo, uma oferta de venda **e** uma de locação em aberto; nunca duas da mesma finalidade.
- Ofertas só ficam `Disponivel` se o imóvel estiver `Ativo`. Imóvel `Inativo` encerra ofertas em aberto (com confirmação).
- Vender o imóvel (oferta `Vendida`) encerra a oferta de locação em aberto, mas **não** interfere em contrato de locação vigente
  (o contrato continua; a troca de locador é tratada como alteração de partes).
- Alterações de preço de oferta são auditadas (valor anterior/novo/usuário).
- Situação "Alugado" exibida no dashboard = existe contrato `Ativo` para o imóvel (derivado, não duplicado).
- Transições do imóvel: `EmCaptacao → Ativo|Inativo`, `Ativo ↔ Indisponivel`, `Ativo|Indisponivel → Inativo`, `Inativo → EmCaptacao`
  (reativação). Passar para `Indisponivel` suspende as ofertas `Disponivel`; `Inativo` encerra todas as ofertas em aberto.
- **Imóvel não é excluído**: o fim do ciclo é `Inativo` (preserva ofertas, vínculos e, nas próximas fases, contratos).
- Oferta nasce como `Rascunho`; `PublishedAt` é gravado na primeira publicação (`Disponivel`). Situações finais
  (`Vendida`, `Alugada`, `Encerrada`) não reabrem: para voltar a anunciar, cria-se nova oferta.
- Corretores do imóvel (`Captador`/`Responsavel`): atribuição por quem tem `records.all`; quem cadastra o imóvel sem
  `records.all` é atribuído automaticamente como Captador (para continuar enxergando o que cadastrou). Trocas encerram o
  vínculo anterior (`EndDate`), preservando o histórico.
- Corretor responsável pela oferta: quem não tem `records.all` só pode indicar a si mesmo.

### Imagens
- Formatos: JPEG, PNG, WebP; até 10 MB cada; até 40 por imóvel (configuráveis em `SystemSettings["uploads.limits"]`).
- Um arquivo por requisição (o frontend envia em sequência e reporta falhas individualmente).
- Tipo determinado pela **assinatura binária e cabeçalho** (dimensões lidas do próprio arquivo); a extensão enviada deve
  corresponder ao tipo detectado. Não há reprocessamento da imagem (o arquivo é servido como foi enviado, com `nosniff`
  e CSP restritiva). Nome físico gerado; primeira imagem vira principal se não houver.
- Imagem repetida no mesmo imóvel (mesmo SHA-256) é recusada (`properties.image_duplicate`).
- Exclusão de imagem remove o arquivo após o commit da transação; se a principal for excluída, a próxima na ordem assume.

## 4. Proprietários e clientes

- CPF/CNPJ validados (dígitos verificadores) e armazenados só com dígitos; únicos entre registros não excluídos.
- Participação: vínculos vigentes de um imóvel devem somar **100,0000%** quando todos tiverem percentual definido.
  Enquanto houver vínculo sem percentual, o imóvel fica com "composição pendente" e **não** pode ter contrato de locação ativado.
- Encerrar vínculo de proprietário registra `EndDate` (histórico), não apaga.
- Cliente: cadastro único por documento. Ao cadastrar com e-mail/telefone já existente, o sistema sugere o registro existente
  (aviso, não bloqueio). Telefones comparados só pelos dígitos (DDI 55 removido); e-mails em minúsculas.
- Proprietário com vínculo vigente em imóvel não pode ser excluído (`owners.has_properties`); exclusão é lógica (`DeletedAt`).
- Sem `owners.bank.read`, os dados bancários não são retornados e, ao salvar, os valores existentes são preservados.
- Cliente/proprietário com vínculo comercial ou financeiro não pode ser excluído; apenas inativado (exclusão lógica bloqueada se houver contrato ativo).

## 5. CRM e roleta Round-Robin

### Leads
- Etapas: Novo → Em contato → Visita agendada → Proposta → Ganho | Perdido. Perdido exige motivo. Ganho/Perdido podem ser reabertos por gerente.
- Toda mudança de etapa/responsável gera `LeadNote` automática. Notas manuais: Nota, Ligação, Mensagem.
- Corretor só vê e altera leads atribuídos a ele. Lead cadastrado por quem não tem `records.all` já nasce atribuído
  a quem cadastrou (modo Manual); quem tem `records.all` escolhe o corretor (`leads.assign`) ou deixa para a roleta.
- Avanços automáticos: abrir negociação → Em contato; agendar visita → Visita agendada; registrar proposta → Proposta;
  converter em venda → Ganho. Nunca regridem a etapa.
- Vincular cliente existente: precisa estar no escopo do usuário **ou** ter o mesmo telefone/e-mail do lead (evita usar
  o vínculo para enxergar clientes de outros corretores). Sem cliente informado, um cliente PF é criado com os dados do
  lead. Depois que o lead tem negociação, o cliente não pode ser trocado.
- Excluir lead (exclusão lógica, `leads.assign`) é bloqueado se houver negociação em aberto.

### Presença
1. A tela de QR (recepção) solicita `POST /api/presence/qr`; o servidor gera token aleatório com validade de **5 min**,
   guarda o hash e devolve a URL `{presence.publicBaseUrl}/presenca/confirmar?t={token}` (URL configurável e acessível na LAN).
   A tela renova o QR antes do vencimento.
2. O corretor, autenticado no celular, abre a URL; o frontend chama `POST /api/presence/confirm` com o token.
3. Somente token **vigente** (não expirado) é aceito. O mesmo token pode ser usado por corretores diferentes dentro da validade.
4. Presença válida por **5 h** a partir da confirmação.
5. Confirmar com presença ainda válida → renova `ExpiresAt`, **mantém** `QueuePosition`.
6. Confirmar com presença expirada (ou primeira vez) → `QueuePosition = NextQueuePosition++` (vai para o **final** da fila).
7. Corretor desativado ou sem perfil Corretor não participa.

### Distribuição
Executada em transação única:
```
BEGIN;
SELECT * FROM LeadDistributionState WHERE Id = 1 FOR UPDATE;          -- serializa a roleta
SELECT lead mais antigo sem responsável e não excluído
   ORDER BY CreatedAt, Id LIMIT 1 FOR UPDATE SKIP LOCKED;              -- (SKIP LOCKED opcional; o lock acima já serializa)
corretores válidos = BrokerPresence com ExpiresAt > agora, usuário ativo, perfil Corretor, ordenados por QueuePosition
próximo = primeiro com QueuePosition > LastAssignedQueuePosition; se nenhum, o primeiro da lista (volta ao início)
UPDATE Leads SET AssignedBrokerId, AssignedAt, AssignmentMode='RoundRobin', Version+1 WHERE Id=? AND AssignedBrokerId IS NULL;
INSERT LeadDistributionHistory (LeadId único)                             -- barreira final contra duplicidade
UPDATE LeadDistributionState SET LastAssignedQueuePosition = próximo.QueuePosition;
COMMIT;
```
- Sem corretor válido: o lead permanece sem responsável (aparece em "Aguardando distribuição"); nada é alterado.
- Corretores expirados são simplesmente ignorados (não "perdem a vez" de forma especial; ao voltar, entram no final).
- Requisições repetidas: o `UPDATE … WHERE AssignedBrokerId IS NULL` + UX no histórico tornam a operação idempotente.
- Disparos **[D8 — aprovada]**: ao criar lead sem responsável; após confirmação de presença, distribui leads pendentes um a um
  (cada um em sua transação); botão "Distribuir pendentes" para gerente.
- Atribuição manual por gerente é permitida, registrada em nota/auditoria, e **não** altera o cursor nem o histórico da roleta.
- Implementação: isolamento `READ COMMITTED` (o `SKIP LOCKED` precisa ver o estado mais recente a cada iteração),
  contexto limpo antes de cada lead e no máximo **200** distribuições por disparo.
- Visibilidade: gerente/assistente veem toda a fila e o histórico recente; corretor vê a fila e apenas as próprias
  distribuições. O token do QR é entregue ao JavaScript de propósito: não é credencial (só confirma presença de quem já
  está autenticado) e vale 5 min. Sem `APP_PUBLIC_URL`, a tela monta o link com a própria origem.
- A tela de confirmação exige um toque explícito em "Confirmar presença" (abrir o link não altera nada) e remove o
  token da URL depois de usado.

## 6. Locações

> Implementado na Fase 6 (2026-12-06). Os pontos marcados *(Fase 6)* detalham ou ajustam o desenho original.

### 6.1 Contratos
- Código `CT-AAAA-NNNN`: ano da criação + número de uma sequência única que **não** reinicia a cada ano *(Fase 6)*.
  Estados: `EmElaboracao` → `AguardandoAssinatura` → `Ativo` ↔ `Suspenso` → `Encerrado` | `Rescindido`
  (`AguardandoAssinatura` pode voltar a `EmElaboracao`).
- Para sair de `EmElaboracao`: imóvel `Ativo`; ≥1 locador com participação somando 100%; ≥1 locatário; datas, valor,
  dia de vencimento (1–28), índice e periodicidade, multa, juros, taxa de administração e garantia definidos.
- Locadores devem ser **proprietários vigentes** do imóvel; participação com até 4 casas, soma exatamente 100%. Locatário,
  fiador e procurador são clientes; uma pessoa não se repete no mesmo papel *(Fase 6)*.
- Corretor responsável deve estar ativo; sem informar, fica o usuário atual *(Fase 6)*.
- Sem sobreposição: o mesmo imóvel não pode ter dois contratos em `AguardandoAssinatura/Ativo/Suspenso` com períodos que se interceptam.
- Ativar exige data de assinatura (não futura, até o término). Marca a oferta de locação como `Alugada` **somente se a
  transição for permitida** (oferta disponível/reservada; caso contrário, o contrato é ativado e a oferta fica como está);
  a negociação de origem passa a `Ganha`, o lead a `Ganho` e as demais negociações em aberto da oferta a `Perdida` *(Fase 6)*.
- Encerrar/rescindir exige data (não futura, não anterior ao início) e motivo. Cobranças de competências posteriores à data
  **sem pagamento** são canceladas com motivo (as com pagamento ficam para tratamento manual) e reajustes pendentes são
  cancelados. A cobrança do mês do encerramento continua possível, proporcional até a data *(Fase 6)*.
- Conversão de negociação de locação: pré-preenche contrato (imóvel, oferta, cliente como locatário, corretor, valor da
  proposta aceita, proprietários vigentes como locadores) com avisos; o rascunho pode ser criado antes da proposta aceita,
  mas a **ativação** a exige. Uma negociação gera no máximo um contrato.
- Rascunho (`EmElaboracao`) pode ser excluído enquanto não tiver ocorrências/manutenções; imóvel, oferta e negociação de um
  rascunho não mudam (excluir e recadastrar) *(Fase 6)*. Contrato encerrado não aceita alterações.
- Alterações de partes registram `EndDate` na parte anterior e criam nova linha (histórico).

### 6.2 Geração de cobranças
- Explícita e em duas etapas: **prévia** (`POST /charges/preview` — calcula sem gravar) → **confirmação**
  (`POST /charges/generate` com a mesma competência e lista de contratos revisada).
- Idempotente: para cada contrato, `INSERT` protegido pelo índice único `(ContractId, ActiveKey)` e bloqueio da linha do
  contrato; contratos que já têm cobrança na competência são reportados como "já gerada", não como erro.
- Itens gerados: `Aluguel` (`CurrentRent`), `AluguelProRata` no 1º/último mês **[D7 — aprovada]** (dias corridos / dias do mês),
  `Condominio` e `Iptu` quando de responsabilidade do locatário e valor informado, taxas e descontos adicionais editáveis na prévia.
- Vencimento: dia `DueDay` do mês seguinte à competência (padrão "aluguel vencido"; o 1º mês, proporcional, vence no mês
  seguinte ao início).
- Contratos cobráveis: `Ativo`, e `Encerrado`/`Rescindido` para competências dentro da vigência efetiva (até a data de
  encerramento); `Suspenso` não gera cobrança *(Fase 6)*.
- Itens manuais *(Fase 6)*: só `TaxaExtra` (> 0), `Desconto` (< 0) e `Ajuste` (≠ 0); aluguel, multa e juros são lançados
  pelo sistema. Com pagamentos registrados, apenas `Ajuste`. O total não pode ficar ≤ 0 nem abaixo do já pago.
- Cancelamento com motivo e somente sem pagamentos (estornar antes); a competência fica livre para reemissão.

### 6.3 Pagamentos
- Uma cobrança aceita vários pagamentos. `Saldo = TotalAmount − PaidAmount`.
- Status: `Pendente` (pago = 0), `ParcialmentePaga` (0 < pago < total), `Paga` (pago = total), `Cancelada`.
  **Vencida** é derivado: não paga integralmente e `DueDate < hoje` (fuso America/Sao_Paulo).
- **Encargos de atraso [D3 — aprovada]**: ao registrar pagamento com data posterior ao vencimento, o sistema calcula e mostra
  para revisão:
  - Multa = `LateFeePercent` × saldo principal vencido (aplicada uma vez por cobrança);
  - Juros = `InterestPercentMonthly` / 30 × dias de atraso × saldo principal vencido (simples, *pro rata die*), contados do
    vencimento ou do último pagamento em atraso já tarifado.
  - Após confirmação, são inseridos itens `Multa`/`Juros` na cobrança (total aumenta) na mesma transação do pagamento.
  - O frontend envia os encargos que exibiu; se diferirem do recálculo no servidor (ex.: outro pagamento entrou antes), a API
    responde **409 `payments.late_changed`** e a tela recarrega a prévia *(Fase 6)*.
  - Usuário com `rentals.payments.reverse` pode dispensar encargos (registro com motivo).
- **Imputação [D4 — aprovada]**: o valor pago é alocado aos itens em ordem: Juros → Multa → Taxas/Condomínio/IPTU → Aluguel.
  Descontos reduzem o total, não recebem alocação.
- Não aceitar valor acima do saldo (não há crédito/adiantamento no MVP). Valor em branco na tela = saldo total.
- Não aceitar pagamento em cobrança `Cancelada` ou já `Paga`; data de pagamento não pode ser futura.
- Registro protegido por `IdempotencyKey` (gerada pelo frontend a cada abertura do formulário) e bloqueio do contrato e da
  cobrança (`FOR UPDATE`).
- **Estorno**: cria registro `Estorno` referenciando o pagamento, com alocações negativas espelhadas, motivo obrigatório,
  recalcula status. Bloqueado enquanto o pagamento estiver em repasse **ativo** (`Calculado` ou `Aprovado`: cancele o repasse
  antes; repasse `Pago` não é cancelável) *(Fase 6)*.

### 6.4 Reajustes
- Índices configuráveis (`AdjustmentIndexes`); o sistema **não** busca nem inventa percentuais.
- Fluxo: proposta (índice, período de referência, percentual, **fonte obrigatória**, competência de vigência — padrão: mês
  de `NextAdjustmentDate`) → aprovação por usuário diferente do proponente com `rentals.adjustments.approve`
  **[D10 — aprovada]** → aplicação. Rejeição exige motivo; proposta ou aprovado pode ser cancelado.
- Só para contratos `Ativo`/`Suspenso`; no máximo um reajuste `Proposto/Aprovado` por contrato (índice único).
- `NewRent = round(PreviousRent × (1 + Percent/100), 2)`. Percentual entre −100 e 100, até 6 casas. Percentual negativo
  permitido (deflação) somente se o contrato não tiver cláusula de piso — no MVP exige confirmação explícita.
- Aplicar atualiza `CurrentRent` e `NextAdjustmentDate += AdjustmentPeriodMonths`; cobranças já geradas não são alteradas
  (diferença de competência já emitida: item `Ajuste`).
- Aplicação **somente a partir da competência de vigência** (`adjustments.not_yet_effective`): aplicar antes faria as
  cobranças dos meses anteriores saírem com o aluguel novo. Se o aluguel do contrato mudou desde a proposta, a aplicação é
  recusada (`adjustments.stale`) *(Fase 6)*.
- Lista de "reajustes pendentes": contratos ativos com `NextAdjustmentDate` ≤ hoje + 30 dias.

### 6.5 Repasses
- Base: alocações de pagamentos efetivados (não estornados) com beneficiário `Proprietario`, ainda não repassadas, com data de
  pagamento até a data informada (não futura). Prévia sem gravar → cálculo; um repasse por proprietário e contrato.
- Para cada alocação e cada locador do contrato (participação do contrato):
  - Bruto = alocação × participação.
  - Taxa de administração = bruto × `AdminFeePercent`, **somente** em itens com `AdminFeeApplies` **[D5 — aprovada]**
    (Aluguel, AluguelProRata, Multa, Juros; Condomínio/IPTU não).
- Deduções (somente em repasse `Calculado`) com autorizador registrado. Dedução de manutenção vinculada: mesma
  propriedade/contrato, situação `Aprovada`/`EmExecucao`/`Concluida`, paga pelo proprietário, e não deduzida em outro repasse
  ativo *(Fase 6)*.
- `Líquido = Bruto − Taxa − Deduções`, não pode ser negativo; repasse **nunca** excede o saldo disponível (soma das alocações
  não repassadas).
- Arredondamento: cálculo por item com 2 casas; a diferença de centavos entre proprietários vai para o de maior participação
  (empate: menor `OwnerId`) para que a soma bata com o total recebido.
- Modalidade "não garantida" **[D6 — aprovada]**: só se repassa o que foi recebido.
- Estados: `Calculado` → `Aprovado` → `Pago` (baixa manual com data não futura e referência; sem transferência bancária
  automática) | `Cancelado` (de `Calculado` ou `Aprovado`, com motivo; libera as alocações para novo cálculo).
- Demonstrativo (imprimível): proprietário, contrato/imóvel, período, itens recebidos, bruto, taxa, deduções, líquido,
  beneficiário (instantâneo mascarado no cálculo).

### 6.6 Garantias, ocorrências e manutenção
- Contrato ativo deve ter garantia `Vigente` ou registro explícito `SemGarantia` (que não convive com garantia vigente).
- Seguro-fiança/título com `ValidTo` é sinalizado ("vence em breve") 30 dias antes do vencimento no detalhe do contrato;
  o alerta no dashboard e os anexos (apólice, documentos) ficam para a Fase 7 (Documentos) *(Fase 6)*.
- Ocorrências: `Aberta` → `Resolvida` (solução obrigatória) | `Cancelada`; data não futura.
- Manutenção (código `MN-NNNNNN`, ligada a imóvel e opcionalmente a contrato): `Aberta` → `EmAnalise` → `Aprovada` →
  `EmExecucao` → `Concluida`, ou `Cancelada` (motivo) de qualquer situação em aberto; histórico por evento. Aprovar e concluir
  exigem custo e quem paga. Quando `ChargeTo=Proprietario`, pode virar dedução de repasse; quando `Locatario`, é lançada
  manualmente como item `TaxaExtra` em cobrança.

## 7. Negociações, visitas e propostas

- Negociação exige cliente, imóvel, oferta em aberto (Disponível/Reservada) e corretor; tipo coerente com a finalidade
  da oferta (Venda → Compra/Venda; Locação → Locação). Não pode haver duas negociações em aberto do mesmo cliente para a
  mesma oferta. Corretor pode negociar e agendar visitas em qualquer oferta publicada vendo só os dados de vitrine (sem
  proprietários); o escopo de imóveis (¹) não muda.
- Situação: Aberta → Em andamento → Proposta (automático com proposta em aberto) → Ganha | Perdida (motivo obrigatório)
  | Cancelada. Sem proposta em aberto/aceita, volta a Em andamento (inclusive quando propostas expiram).
- Visita: não permitir duas visitas do mesmo corretor com horários sobrepostos (aviso para o mesmo imóvel). Horários sem
  fuso são recusados (400). Realizada/Não compareceu só depois do horário de início.
- Proposta: validade obrigatória; vencida a validade, passa a `Expirada` (derivado na leitura e consolidado ao alterar).
  Aceitar uma proposta recusa automaticamente as demais em aberto da mesma negociação.
- Converter em venda: proposta aceita; marca negociação `Ganha` com valor/data, oferta `Vendida`, lead `Ganho`; as
  demais negociações em aberto da oferta são encerradas como perdidas. Bloqueia a linha do imóvel e depois a da
  negociação (`FOR UPDATE`), na mesma ordem de outras alterações de oferta.
- Converter em locação: ver §6.1.

## 8. Documentos, auditoria e LGPD

- Documentos ligados a exatamente uma entidade: imóvel, proprietário, cliente, contrato, negociação, garantia (anexos como
  apólice, carta de fiança, comprovante de caução) ou manutenção.
- Listar, enviar e baixar exige `documents.read`/`documents.write` **e** a leitura do registro de destino: permissão do
  módulo (sem ela, 403) e escopo de dados (fora dele, 404). Garantia segue a permissão de contratos.
- Formatos aceitos: PDF, JPG, PNG e WebP, validados pela assinatura binária; a extensão deve corresponder ao conteúdo.
  Tamanho máximo em `uploads.limits.maxDocumentMb` (padrão 20 MB, até 24 MB). O mesmo arquivo (SHA-256) não é anexado
  duas vezes ao mesmo registro (`documents.duplicate`, 422). Título padrão = nome do arquivo.
- Download só pela API, como anexo (`attachment`, `nosniff`, CSP `sandbox`, `no-store`), e registrado na auditoria.
- Remoção é lógica (`DeletedAt`); só quem enviou ou um usuário com `records.all`. O arquivo permanece no storage.
- Auditar: criação/alteração/exclusão lógica de imóveis, ofertas (preço), proprietários, clientes, leads (etapa/responsável),
  contratos (status, partes, valores), cobranças (geração, cancelamento, ajustes), pagamentos, estornos, reajustes, repasses,
  login/logout/falhas, alterações de permissões e configurações.
- Mascarar em auditoria e logs: senha, tokens, CPF/CNPJ (exceto 3 primeiros e 2 últimos dígitos), conta bancária (últimos 4 dígitos),
  chave PIX.
- Também são auditados: anexos, remoções e downloads de documentos; alterações de configurações (`SettingsChanged`, antes/depois).
- Consulta da auditoria (`audit.read`): filtros por período (até 366 dias), usuário, entidade, registro, ação e texto;
  somente leitura. Enums aparecem como texto no JSON de alterações.
- Retenção e finalidade documentadas; exportação/eliminação de dados pessoais sob demanda fica para versão posterior,
  respeitando obrigações legais de guarda de registros financeiros.

### 8.1 Configurações

- Leitura e alteração exigem `settings.manage`; o perfil da empresa (nome, razão social, CNPJ, CRECI, contato, endereço) é
  legível por qualquer usuário autenticado, para impressão de demonstrativos.
- Seções: perfil da empresa, presença da roleta (validade 1–24 h, QR 1–60 min, URL pública http(s) sem query/fragmento),
  padrões de locação (multa e juros 0–100%) e limites de upload (imagem e documento até 24 MB; imagens por imóvel até o
  máximo do domínio). Os padrões de locação só preenchem multa e juros não informados em contratos em elaboração;
  contratos já gravados não mudam.
- Cada gravação envia o `updatedAt` lido; se outro usuário salvou antes, 409 (`concurrency`) e a tela recarrega.

## 9. Relatórios

Sempre distinguir: **previsto** (total das cobranças da competência), **vencido** (saldo de cobranças com vencimento passado),
**recebido** (pagamentos − estornos no período, por data de pagamento) e **repassado** (repasses `Pago` no período).
Relatórios: recebimentos por período, inadimplência (aging 1–30/31–60/61–90/>90), contratos ativos e vencendo (30/60/90 dias),
reajustes (pendentes/aplicados), repasses (pendentes/pagos), receita bruta de aluguel, taxas de administração.
Agregações feitas no banco, com filtros e paginação.

Definições adotadas (Fase 7):
- **Previsto**: soma do total das cobranças não canceladas, pela competência.
- **Recebido**: pagamentos menos estornos, pela data do pagamento. **Receita bruta de aluguel**: parte do recebido
  alocada em itens de aluguel (inclusive pró-rata). **Taxa de administração**: a apurada nos repasses ativos, pela
  data do recebimento que a originou.
- **Vencido**: saldo (total − pago) das cobranças em aberto com vencimento anterior a hoje; aging por dias de atraso
  (1–30, 31–60, 61–90, >90).
- **Repassado**: líquido dos repasses `Pago`, pela data da baixa. **Repasses pendentes**: `Calculado` ou `Aprovado`.
- Períodos em datas civis de America/Sao_Paulo; visão mensal até 24 meses; listas até 366 dias, paginadas.
- `reports.financial` dá acesso aos relatórios financeiros e de locação; `reports.commercial` ao comercial (leads por
  origem, desempenho por corretor). Todos respeitam o escopo de dados: sem `records.all`, só a própria carteira.

### 9.1 Dashboard

Indicadores do dia e do mês, calculados no banco. Cada seção aparece só com a permissão do módulo (imóveis, leads,
negociações, locações, financeiro, visitas) e dentro do escopo do usuário. Alertas: cobranças em atraso, contratos
terminando em 30 dias, reajustes a vencer/aprovar, garantias vencidas ou vencendo em 30 dias, manutenções urgentes,
leads sem responsável e repasses a aprovar/pagar. A atividade recente vem da auditoria (sem login/logout/downloads).
