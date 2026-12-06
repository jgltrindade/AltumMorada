import { z } from 'zod'
import { offerPurposeSchema, offerStatusSchema } from '@/features/shared/real-estate'
import { decimalToInput, onlyDigits, optionalDecimal, toOptionalNumber, toOptionalText } from '@/lib/brazil'

/** Espelha Domain/Commercial/CommercialEnums.cs (enums trafegam como texto). */
export const LEAD_SOURCES = ['Site', 'Portal', 'Indicacao', 'Telefone', 'WhatsApp', 'Placa', 'Redes', 'Presencial', 'Outro'] as const
export const leadSourceSchema = z.enum(LEAD_SOURCES)
export type LeadSource = z.infer<typeof leadSourceSchema>
export const LEAD_SOURCE_LABEL: Record<LeadSource, string> = {
  Site: 'Site', Portal: 'Portal', Indicacao: 'Indicação', Telefone: 'Telefone', WhatsApp: 'WhatsApp', Placa: 'Placa',
  Redes: 'Redes sociais', Presencial: 'Presencial', Outro: 'Outro',
}

export const leadInterestSchema = z.enum(['Compra', 'Locacao'])
export type LeadInterest = z.infer<typeof leadInterestSchema>
export const LEAD_INTEREST_LABEL: Record<LeadInterest, string> = { Compra: 'Compra', Locacao: 'Locação' }

export const LEAD_STAGES = ['Novo', 'EmContato', 'VisitaAgendada', 'Proposta', 'Ganho', 'Perdido'] as const
export const leadStageSchema = z.enum(LEAD_STAGES)
export type LeadStage = z.infer<typeof leadStageSchema>
export const LEAD_STAGE_LABEL: Record<LeadStage, string> = {
  Novo: 'Novo', EmContato: 'Em contato', VisitaAgendada: 'Visita agendada', Proposta: 'Proposta', Ganho: 'Ganho', Perdido: 'Perdido',
}
export const isClosedStage = (s: LeadStage) => s === 'Ganho' || s === 'Perdido'

export const assignmentModeSchema = z.enum(['RoundRobin', 'Manual'])
export type AssignmentMode = z.infer<typeof assignmentModeSchema>
export const ASSIGNMENT_MODE_LABEL: Record<AssignmentMode, string> = { RoundRobin: 'Roleta', Manual: 'Manual' }

export const leadNoteKindSchema = z.enum(['Nota', 'Ligacao', 'Mensagem', 'MudancaEtapa', 'Atribuicao'])
export type LeadNoteKind = z.infer<typeof leadNoteKindSchema>
export const LEAD_NOTE_KIND_LABEL: Record<LeadNoteKind, string> = {
  Nota: 'Nota', Ligacao: 'Ligação', Mensagem: 'Mensagem', MudancaEtapa: 'Mudança de etapa', Atribuicao: 'Atribuição',
}
export const MANUAL_NOTE_KINDS = ['Nota', 'Ligacao', 'Mensagem'] as const satisfies readonly LeadNoteKind[]

export const distributionTriggerSchema = z.enum(['LeadCriado', 'PresencaConfirmada', 'Manual'])
export type DistributionTrigger = z.infer<typeof distributionTriggerSchema>
export const DISTRIBUTION_TRIGGER_LABEL: Record<DistributionTrigger, string> = {
  LeadCriado: 'Lead cadastrado', PresencaConfirmada: 'Presença confirmada', Manual: 'Disparo manual',
}

export const negotiationTypeSchema = z.enum(['Compra', 'Venda', 'Locacao'])
export type NegotiationType = z.infer<typeof negotiationTypeSchema>
export const NEGOTIATION_TYPE_LABEL: Record<NegotiationType, string> = { Compra: 'Compra', Venda: 'Venda', Locacao: 'Locação' }

export const NEGOTIATION_STATUSES = ['Aberta', 'EmAndamento', 'Proposta', 'Ganha', 'Perdida', 'Cancelada'] as const
export const negotiationStatusSchema = z.enum(NEGOTIATION_STATUSES)
export type NegotiationStatus = z.infer<typeof negotiationStatusSchema>
export const NEGOTIATION_STATUS_LABEL: Record<NegotiationStatus, string> = {
  Aberta: 'Aberta', EmAndamento: 'Em andamento', Proposta: 'Proposta', Ganha: 'Ganha', Perdida: 'Perdida', Cancelada: 'Cancelada',
}
export const isOpenNegotiation = (s: NegotiationStatus) => s === 'Aberta' || s === 'EmAndamento' || s === 'Proposta'

/** Transições manuais (Negotiation.CanTransition); "Ganha" só pela conversão. */
export function negotiationTransitions(status: NegotiationStatus): NegotiationStatus[] {
  if (!isOpenNegotiation(status)) return []
  return status === 'EmAndamento' ? ['Perdida', 'Cancelada'] : ['EmAndamento', 'Perdida', 'Cancelada']
}

export const PROPOSAL_STATUSES = ['Rascunho', 'Enviada', 'ContraProposta', 'Aceita', 'Recusada', 'Expirada', 'Cancelada'] as const
export const proposalStatusSchema = z.enum(PROPOSAL_STATUSES)
export type ProposalStatus = z.infer<typeof proposalStatusSchema>
export const PROPOSAL_STATUS_LABEL: Record<ProposalStatus, string> = {
  Rascunho: 'Rascunho', Enviada: 'Enviada', ContraProposta: 'Contraproposta', Aceita: 'Aceita', Recusada: 'Recusada', Expirada: 'Expirada', Cancelada: 'Cancelada',
}
export const isOpenProposal = (s: ProposalStatus) => s === 'Rascunho' || s === 'Enviada' || s === 'ContraProposta'

/** Transições manuais (Proposal.CanTransition); expiração é automática. */
export function proposalTransitions(status: ProposalStatus): ProposalStatus[] {
  switch (status) {
    case 'Rascunho':
      return ['Enviada', 'Cancelada']
    case 'Enviada':
      return ['ContraProposta', 'Aceita', 'Recusada', 'Cancelada']
    case 'ContraProposta':
      return ['Enviada', 'Aceita', 'Recusada', 'Cancelada']
    default:
      return []
  }
}
/** Transições que podem trazer novo valor. */
export const proposalTransitionAcceptsAmount = (to: ProposalStatus) => to === 'ContraProposta' || to === 'Enviada'

export const paymentMethodSchema = z.enum(['AVista', 'Financiamento', 'FGTS', 'Permuta', 'Parcelado', 'Outro'])
export type PaymentMethod = z.infer<typeof paymentMethodSchema>
export const PAYMENT_METHOD_LABEL: Record<PaymentMethod, string> = {
  AVista: 'À vista', Financiamento: 'Financiamento', FGTS: 'FGTS', Permuta: 'Permuta', Parcelado: 'Parcelado', Outro: 'Outro',
}

export const VISIT_STATUSES = ['Agendada', 'Confirmada', 'Realizada', 'Cancelada', 'NaoCompareceu'] as const
export const visitStatusSchema = z.enum(VISIT_STATUSES)
export type VisitStatus = z.infer<typeof visitStatusSchema>
export const VISIT_STATUS_LABEL: Record<VisitStatus, string> = {
  Agendada: 'Agendada', Confirmada: 'Confirmada', Realizada: 'Realizada', Cancelada: 'Cancelada', NaoCompareceu: 'Não compareceu',
}
export const isActiveVisit = (s: VisitStatus) => s === 'Agendada' || s === 'Confirmada'
/** Realizada/Não compareceu só depois do início (mesma regra de PropertyVisit.ChangeStatus). */
export function visitTransitions(status: VisitStatus, started = true): VisitStatus[] {
  const outcome: VisitStatus[] = started ? ['Realizada', 'NaoCompareceu'] : []
  if (status === 'Agendada') return ['Confirmada', ...outcome, 'Cancelada']
  if (status === 'Confirmada') return [...outcome, 'Cancelada']
  return []
}

// ---------------- DTOs (espelham Application/Commercial/CommercialDtos.cs) ----------------

export const leadListItemSchema = z.object({
  id: z.number(),
  name: z.string(),
  phone: z.string().nullable(),
  email: z.string().nullable(),
  source: leadSourceSchema,
  interest: leadInterestSchema,
  stage: leadStageSchema,
  assignedBrokerId: z.number().nullable(),
  assignedBrokerName: z.string().nullable(),
  assignmentMode: assignmentModeSchema.nullable(),
  propertyCode: z.string().nullable(),
  clientId: z.number().nullable(),
  createdAt: z.string(),
  stageChangedAt: z.string(),
  version: z.number(),
})
export type LeadListItem = z.infer<typeof leadListItemSchema>

export const leadBoardSchema = z.object({
  columns: z.array(z.object({ stage: leadStageSchema, count: z.number(), items: z.array(leadListItemSchema) })),
  limit: z.number(),
})
export type LeadBoard = z.infer<typeof leadBoardSchema>

export const leadNoteSchema = z.object({
  id: z.number(),
  kind: leadNoteKindSchema,
  content: z.string(),
  createdAt: z.string(),
  createdById: z.number().nullable(),
  createdByName: z.string().nullable(),
})
export type LeadNote = z.infer<typeof leadNoteSchema>

export const negotiationRefSchema = z.object({
  id: z.number(),
  code: z.string(),
  status: negotiationStatusSchema,
  type: negotiationTypeSchema,
  propertyCode: z.string(),
})

export const leadDetailSchema = z.object({
  id: z.number(),
  name: z.string(),
  phone: z.string().nullable(),
  email: z.string().nullable(),
  source: leadSourceSchema,
  interest: leadInterestSchema,
  desiredRegion: z.string().nullable(),
  priceMin: z.number().nullable(),
  priceMax: z.number().nullable(),
  propertyId: z.number().nullable(),
  propertyCode: z.string().nullable(),
  propertyTitle: z.string().nullable(),
  clientId: z.number().nullable(),
  clientName: z.string().nullable(),
  stage: leadStageSchema,
  lostReason: z.string().nullable(),
  stageChangedAt: z.string(),
  assignedBrokerId: z.number().nullable(),
  assignedBrokerName: z.string().nullable(),
  assignedAt: z.string().nullable(),
  assignmentMode: assignmentModeSchema.nullable(),
  distribution: z
    .object({ brokerId: z.number(), brokerName: z.string(), queuePosition: z.number(), distributedAt: z.string(), trigger: distributionTriggerSchema })
    .nullable(),
  notes: z.array(leadNoteSchema),
  negotiations: z.array(negotiationRefSchema),
  createdAt: z.string(),
  updatedAt: z.string().nullable(),
  version: z.number(),
})
export type LeadDetail = z.infer<typeof leadDetailSchema>

export const clientMatchSchema = z.object({ id: z.number(), name: z.string(), matchedBy: z.array(z.string()) })
export type ClientMatch = z.infer<typeof clientMatchSchema>

export const distributionResultSchema = z.object({ distributed: z.number(), pending: z.number(), availableBrokers: z.number() })
export type DistributionResult = z.infer<typeof distributionResultSchema>

export const qrTokenSchema = z.object({ token: z.string(), url: z.string().nullable(), expiresAt: z.string(), ttlSeconds: z.number() })
export type QrTokenResult = z.infer<typeof qrTokenSchema>

/** `rejoined`: true = (re)entrou no fim da fila; false = renovou mantendo a posição. */
export const presenceConfirmResultSchema = z.object({ queuePosition: z.number(), expiresAt: z.string(), rejoined: z.boolean(), distributed: z.number() })
export type PresenceConfirmResult = z.infer<typeof presenceConfirmResultSchema>

export const myPresenceSchema = z.object({
  isBroker: z.boolean(),
  isValid: z.boolean(),
  queuePosition: z.number().nullable(),
  confirmedAt: z.string().nullable(),
  expiresAt: z.string().nullable(),
  order: z.number().nullable(),
})
export type MyPresence = z.infer<typeof myPresenceSchema>

export const rouletteStatusSchema = z.object({
  lastAssignedQueuePosition: z.number(),
  queue: z.array(
    z.object({ brokerId: z.number(), name: z.string(), queuePosition: z.number(), confirmedAt: z.string(), expiresAt: z.string(), order: z.number() }),
  ),
  pendingLeads: z.number(),
  recent: z.array(
    z.object({
      leadId: z.number(),
      leadName: z.string(),
      brokerId: z.number(),
      brokerName: z.string(),
      queuePosition: z.number(),
      distributedAt: z.string(),
      trigger: distributionTriggerSchema,
    }),
  ),
  validityHours: z.number(),
})
export type RouletteStatus = z.infer<typeof rouletteStatusSchema>

export const negotiationListItemSchema = z.object({
  id: z.number(),
  code: z.string(),
  type: negotiationTypeSchema,
  status: negotiationStatusSchema,
  clientId: z.number(),
  clientName: z.string(),
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  offerPrice: z.number(),
  targetAmount: z.number().nullable(),
  closedAmount: z.number().nullable(),
  brokerId: z.number(),
  brokerName: z.string(),
  openedAt: z.string(),
  closedAt: z.string().nullable(),
  version: z.number(),
})
export type NegotiationListItem = z.infer<typeof negotiationListItemSchema>

export const proposalSchema = z.object({
  id: z.number(),
  amount: z.number(),
  conditions: z.string().nullable(),
  paymentMethod: paymentMethodSchema,
  validUntil: z.string(),
  status: proposalStatusSchema,
  effectiveStatus: proposalStatusSchema,
  createdAt: z.string(),
  events: z.array(
    z.object({
      id: z.number(),
      fromStatus: proposalStatusSchema.nullable(),
      toStatus: proposalStatusSchema,
      amount: z.number().nullable(),
      comment: z.string().nullable(),
      createdAt: z.string(),
      createdByName: z.string().nullable(),
    }),
  ),
  version: z.number(),
})
export type Proposal = z.infer<typeof proposalSchema>

export const visitSchema = z.object({
  id: z.number(),
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  propertyAddress: z.string().nullable(),
  clientId: z.number(),
  clientName: z.string(),
  brokerId: z.number(),
  brokerName: z.string(),
  negotiationId: z.number().nullable(),
  negotiationCode: z.string().nullable(),
  leadId: z.number().nullable(),
  scheduledStart: z.string(),
  scheduledEnd: z.string(),
  status: visitStatusSchema,
  result: z.string().nullable(),
  feedback: z.string().nullable(),
  notes: z.string().nullable(),
  version: z.number(),
})
export type Visit = z.infer<typeof visitSchema>

export const visitResultSchema = z.object({ visit: visitSchema, warnings: z.array(z.string()) })
export type VisitResult = z.infer<typeof visitResultSchema>

export const negotiationDetailSchema = z.object({
  id: z.number(),
  code: z.string(),
  type: negotiationTypeSchema,
  status: negotiationStatusSchema,
  clientId: z.number(),
  clientName: z.string(),
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  propertyAddress: z.string().nullable(),
  offerId: z.number(),
  offerPurpose: offerPurposeSchema,
  offerPrice: z.number(),
  offerStatus: offerStatusSchema,
  brokerId: z.number(),
  brokerName: z.string(),
  leadId: z.number().nullable(),
  leadName: z.string().nullable(),
  targetAmount: z.number().nullable(),
  openedAt: z.string(),
  closedAt: z.string().nullable(),
  closedAmount: z.number().nullable(),
  lostReason: z.string().nullable(),
  notes: z.string().nullable(),
  proposals: z.array(proposalSchema),
  visits: z.array(visitSchema),
  createdAt: z.string(),
  version: z.number(),
})
export type NegotiationDetail = z.infer<typeof negotiationDetailSchema>

export const availableOfferSchema = z.object({
  offerId: z.number(),
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  district: z.string().nullable(),
  city: z.string().nullable(),
  purpose: offerPurposeSchema,
  price: z.number(),
  status: offerStatusSchema,
})
export type AvailableOffer = z.infer<typeof availableOfferSchema>

// ---------------- Parâmetros de listagem ----------------

export interface LeadListParams {
  search: string
  stage: LeadStage | null
  source: LeadSource | null
  brokerId: number | null
  unassigned: boolean
  page: number
  pageSize: number
}

export interface NegotiationListParams {
  search: string
  status: NegotiationStatus | null
  openOnly: boolean
  page: number
  pageSize: number
}

export interface VisitListParams {
  from: string | null
  to: string | null
  status: VisitStatus | null
  brokerId: number | null
  page: number
  pageSize: number
}

// ---------------- Formulários ----------------

const text = (max: number) => z.string().trim().max(max, `Máximo de ${max} caracteres.`)

/** Telefone brasileiro: DDD + número (aceita DDI 55). */
export function normalizePhone(value: string): string {
  let digits = onlyDigits(value)
  if ((digits.length === 12 || digits.length === 13) && digits.startsWith('55')) digits = digits.slice(2)
  return digits
}

/** Espelha LeadRequestValidator.cs. */
export const leadFormSchema = z
  .object({
    name: z.string().trim().min(1, 'Informe o nome do lead.').max(150, 'Máximo de 150 caracteres.'),
    phone: text(30),
    email: text(200),
    source: leadSourceSchema,
    interest: leadInterestSchema,
    desiredRegion: text(200),
    priceMin: optionalDecimal({ label: 'Preço mínimo' }),
    priceMax: optionalDecimal({ label: 'Preço máximo' }),
    assignedBrokerId: z.string(),
    notes: text(2000),
  })
  .superRefine((v, ctx) => {
    if (!v.phone && !v.email) ctx.addIssue({ code: 'custom', path: ['phone'], message: 'Informe telefone ou e-mail do lead.' })
    if (v.phone) {
      const len = normalizePhone(v.phone).length
      if (len < 10 || len > 11) ctx.addIssue({ code: 'custom', path: ['phone'], message: 'Use DDD + número (10 ou 11 dígitos).' })
    }
    if (v.email && !z.email().safeParse(v.email).success) ctx.addIssue({ code: 'custom', path: ['email'], message: 'E-mail inválido.' })
    const min = toOptionalNumber(v.priceMin)
    const max = toOptionalNumber(v.priceMax)
    if (min !== null && max !== null && min > max) ctx.addIssue({ code: 'custom', path: ['priceMax'], message: 'O preço máximo deve ser maior ou igual ao mínimo.' })
  })
export type LeadFormValues = z.input<typeof leadFormSchema>

export const emptyLeadForm: LeadFormValues = {
  name: '', phone: '', email: '', source: 'Site', interest: 'Compra', desiredRegion: '', priceMin: '', priceMax: '', assignedBrokerId: '', notes: '',
}

export function leadToForm(l: LeadDetail): LeadFormValues {
  return {
    name: l.name,
    phone: l.phone ?? '',
    email: l.email ?? '',
    source: l.source,
    interest: l.interest,
    desiredRegion: l.desiredRegion ?? '',
    priceMin: decimalToInput(l.priceMin),
    priceMax: decimalToInput(l.priceMax),
    assignedBrokerId: '',
    notes: '',
  }
}

export interface LeadRequestBody {
  name: string
  phone: string | null
  email: string | null
  source: LeadSource
  interest: LeadInterest
  desiredRegion: string | null
  priceMin: number | null
  priceMax: number | null
  propertyId: number | null
  assignedBrokerId: number | null
  notes: string | null
}

export function leadFormToRequest(v: LeadFormValues, propertyId: number | null = null): LeadRequestBody {
  return {
    name: v.name.trim(),
    phone: toOptionalText(v.phone),
    email: toOptionalText(v.email)?.toLowerCase() ?? null,
    source: v.source,
    interest: v.interest,
    desiredRegion: toOptionalText(v.desiredRegion),
    priceMin: toOptionalNumber(v.priceMin),
    priceMax: toOptionalNumber(v.priceMax),
    propertyId,
    assignedBrokerId: v.assignedBrokerId ? Number(v.assignedBrokerId) : null,
    notes: toOptionalText(v.notes),
  }
}

/** Espelha ProposalRequestValidator.cs + regra de validade não vencida. */
export const proposalFormSchema = z.object({
  amount: optionalDecimal({ label: 'Valor' }).refine((v) => v.trim() !== '' && (toOptionalNumber(v) ?? 0) > 0, 'Informe um valor maior que zero.'),
  paymentMethod: paymentMethodSchema,
  validUntil: z.string().min(1, 'Informe a validade da proposta.'),
  conditions: text(2000),
})
export type ProposalFormValues = z.input<typeof proposalFormSchema>

// ---------------- Datas e horários ----------------

const SAO_PAULO_OFFSET = '-03:00' // Brasil sem horário de verão desde 2019 (mesma premissa do backend).

/** "aaaa-mm-ddThh:mm" (input datetime-local, horário de Brasília) → ISO UTC. */
export function localDateTimeToUtc(value: string): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(value)) return null
  const date = new Date(`${value}:00${SAO_PAULO_OFFSET}`)
  return Number.isNaN(date.getTime()) ? null : date.toISOString()
}

/** ISO UTC → "aaaa-mm-ddThh:mm" no horário de Brasília (para inputs datetime-local). */
export function utcToLocalDateTime(isoUtc: string): string {
  const date = new Date(isoUtc)
  if (Number.isNaN(date.getTime())) return ''
  const local = new Date(date.getTime() - 3 * 60 * 60 * 1000)
  return local.toISOString().slice(0, 16)
}

/** Data civil de hoje em Brasília ("aaaa-mm-dd"). */
export function todaySaoPaulo(now: Date = new Date()): string {
  return new Date(now.getTime() - 3 * 60 * 60 * 1000).toISOString().slice(0, 10)
}

export function addDays(isoDate: string, days: number): string {
  const d = new Date(`${isoDate}T12:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

/** Formulário de visita: horários no fuso de Brasília. */
export const visitFormSchema = z
  .object({
    start: z.string().min(1, 'Informe o início.'),
    durationMinutes: z.string(),
    notes: text(1000),
  })
  .superRefine((v, ctx) => {
    if (!localDateTimeToUtc(v.start)) ctx.addIssue({ code: 'custom', path: ['start'], message: 'Data e hora inválidas.' })
    const minutes = Number(v.durationMinutes)
    if (!Number.isInteger(minutes) || minutes < 15 || minutes > 480)
      ctx.addIssue({ code: 'custom', path: ['durationMinutes'], message: 'Duração entre 15 minutos e 8 horas.' })
  })
export type VisitFormValues = z.input<typeof visitFormSchema>

export function visitPeriod(v: VisitFormValues): { scheduledStart: string; scheduledEnd: string } | null {
  const start = localDateTimeToUtc(v.start)
  if (!start) return null
  const end = new Date(new Date(start).getTime() + Number(v.durationMinutes) * 60_000).toISOString()
  return { scheduledStart: start, scheduledEnd: end }
}

/** Monta o link do QR: usa a URL pública configurada no servidor ou, sem ela, a origem atual da SPA. */
export function qrConfirmUrl(token: string, serverUrl: string | null, origin: string): string {
  return serverUrl ?? `${origin}/presenca/confirmar?t=${encodeURIComponent(token)}`
}
