import { z } from 'zod'
import { offerStatusSchema } from '@/features/shared/real-estate'

/** Espelha Domain/Rentals/RentalEnums.cs e Application/Rentals/RentalDtos.cs (enums trafegam como texto). */

// ---------------- Enums ----------------

export const CONTRACT_STATUSES = ['EmElaboracao', 'AguardandoAssinatura', 'Ativo', 'Suspenso', 'Encerrado', 'Rescindido'] as const
export const contractStatusSchema = z.enum(CONTRACT_STATUSES)
export type ContractStatus = z.infer<typeof contractStatusSchema>
export const CONTRACT_STATUS_LABEL: Record<ContractStatus, string> = {
  EmElaboracao: 'Em elaboração',
  AguardandoAssinatura: 'Aguardando assinatura',
  Ativo: 'Ativo',
  Suspenso: 'Suspenso',
  Encerrado: 'Encerrado',
  Rescindido: 'Rescindido',
}
export const isTerminatedContract = (s: ContractStatus) => s === 'Encerrado' || s === 'Rescindido'

export const PARTY_ROLES = ['Locador', 'Locatario', 'Fiador', 'Procurador'] as const
export const partyRoleSchema = z.enum(PARTY_ROLES)
export type PartyRole = z.infer<typeof partyRoleSchema>
export const PARTY_ROLE_LABEL: Record<PartyRole, string> = { Locador: 'Locador', Locatario: 'Locatário', Fiador: 'Fiador', Procurador: 'Procurador' }

export const GUARANTEE_TYPES = ['Caucao', 'Fiador', 'SeguroFianca', 'TituloCapitalizacao', 'SemGarantia'] as const
export const guaranteeTypeSchema = z.enum(GUARANTEE_TYPES)
export type GuaranteeType = z.infer<typeof guaranteeTypeSchema>
export const GUARANTEE_TYPE_LABEL: Record<GuaranteeType, string> = {
  Caucao: 'Caução',
  Fiador: 'Fiador',
  SeguroFianca: 'Seguro-fiança',
  TituloCapitalizacao: 'Título de capitalização',
  SemGarantia: 'Sem garantia',
}

export const GUARANTEE_STATUSES = ['Vigente', 'Vencida', 'Devolvida', 'Executada', 'Cancelada'] as const
export const guaranteeStatusSchema = z.enum(GUARANTEE_STATUSES)
export type GuaranteeStatus = z.infer<typeof guaranteeStatusSchema>
export const GUARANTEE_STATUS_LABEL: Record<GuaranteeStatus, string> = {
  Vigente: 'Vigente',
  Vencida: 'Vencida',
  Devolvida: 'Devolvida',
  Executada: 'Executada',
  Cancelada: 'Cancelada',
}

export const CHARGE_STATUSES = ['Pendente', 'ParcialmentePaga', 'Paga', 'Cancelada'] as const
export const chargeStatusSchema = z.enum(CHARGE_STATUSES)
export type ChargeStatus = z.infer<typeof chargeStatusSchema>
export const CHARGE_STATUS_LABEL: Record<ChargeStatus, string> = {
  Pendente: 'Pendente',
  ParcialmentePaga: 'Parcialmente paga',
  Paga: 'Paga',
  Cancelada: 'Cancelada',
}
export const isOpenCharge = (s: ChargeStatus) => s === 'Pendente' || s === 'ParcialmentePaga'

export const CHARGE_ITEM_TYPES = ['Aluguel', 'AluguelProRata', 'Condominio', 'Iptu', 'TaxaExtra', 'Desconto', 'Multa', 'Juros', 'Ajuste'] as const
export const chargeItemTypeSchema = z.enum(CHARGE_ITEM_TYPES)
export type ChargeItemType = z.infer<typeof chargeItemTypeSchema>
export const CHARGE_ITEM_TYPE_LABEL: Record<ChargeItemType, string> = {
  Aluguel: 'Aluguel',
  AluguelProRata: 'Aluguel pró-rata',
  Condominio: 'Condomínio',
  Iptu: 'IPTU',
  TaxaExtra: 'Taxa extra',
  Desconto: 'Desconto',
  Multa: 'Multa',
  Juros: 'Juros',
  Ajuste: 'Ajuste',
}
/** Itens que podem ser lançados manualmente numa cobrança em aberto (ChargeItemRequestValidator). */
export const MANUAL_CHARGE_ITEM_TYPES = ['TaxaExtra', 'Desconto', 'Ajuste'] as const satisfies readonly ChargeItemType[]

export const chargeBeneficiarySchema = z.enum(['Proprietario', 'Imobiliaria', 'Terceiro'])
export type ChargeBeneficiary = z.infer<typeof chargeBeneficiarySchema>
export const CHARGE_BENEFICIARY_LABEL: Record<ChargeBeneficiary, string> = { Proprietario: 'Proprietário', Imobiliaria: 'Imobiliária', Terceiro: 'Terceiro' }

export const paymentKindSchema = z.enum(['Pagamento', 'Estorno'])
export type PaymentKind = z.infer<typeof paymentKindSchema>

export const RENTAL_PAYMENT_METHODS = ['Pix', 'Boleto', 'Transferencia', 'Dinheiro', 'Cheque', 'Cartao', 'Outro'] as const
export const rentalPaymentMethodSchema = z.enum(RENTAL_PAYMENT_METHODS)
export type RentalPaymentMethod = z.infer<typeof rentalPaymentMethodSchema>
export const RENTAL_PAYMENT_METHOD_LABEL: Record<RentalPaymentMethod, string> = {
  Pix: 'Pix',
  Boleto: 'Boleto',
  Transferencia: 'Transferência',
  Dinheiro: 'Dinheiro',
  Cheque: 'Cheque',
  Cartao: 'Cartão',
  Outro: 'Outro',
}

export const ADJUSTMENT_STATUSES = ['Proposto', 'Aprovado', 'Aplicado', 'Rejeitado', 'Cancelado'] as const
export const adjustmentStatusSchema = z.enum(ADJUSTMENT_STATUSES)
export type AdjustmentStatus = z.infer<typeof adjustmentStatusSchema>
export const ADJUSTMENT_STATUS_LABEL: Record<AdjustmentStatus, string> = {
  Proposto: 'Proposto',
  Aprovado: 'Aprovado',
  Aplicado: 'Aplicado',
  Rejeitado: 'Rejeitado',
  Cancelado: 'Cancelado',
}

export const TRANSFER_STATUSES = ['Calculado', 'Aprovado', 'Pago', 'Cancelado'] as const
export const transferStatusSchema = z.enum(TRANSFER_STATUSES)
export type TransferStatus = z.infer<typeof transferStatusSchema>
export const TRANSFER_STATUS_LABEL: Record<TransferStatus, string> = { Calculado: 'Calculado', Aprovado: 'Aprovado', Pago: 'Pago', Cancelado: 'Cancelado' }

export const DEDUCTION_TYPES = ['Manutencao', 'Iptu', 'Condominio', 'Outro'] as const
export const deductionTypeSchema = z.enum(DEDUCTION_TYPES)
export type DeductionType = z.infer<typeof deductionTypeSchema>
export const DEDUCTION_TYPE_LABEL: Record<DeductionType, string> = { Manutencao: 'Manutenção', Iptu: 'IPTU', Condominio: 'Condomínio', Outro: 'Outro' }

export const OCCURRENCE_TYPES = ['Notificacao', 'Reclamacao', 'Vistoria', 'Acordo', 'Outro'] as const
export const occurrenceTypeSchema = z.enum(OCCURRENCE_TYPES)
export type OccurrenceType = z.infer<typeof occurrenceTypeSchema>
export const OCCURRENCE_TYPE_LABEL: Record<OccurrenceType, string> = {
  Notificacao: 'Notificação',
  Reclamacao: 'Reclamação',
  Vistoria: 'Vistoria',
  Acordo: 'Acordo',
  Outro: 'Outro',
}

export const occurrenceStatusSchema = z.enum(['Aberta', 'Resolvida', 'Cancelada'])
export type OccurrenceStatus = z.infer<typeof occurrenceStatusSchema>
export const OCCURRENCE_STATUS_LABEL: Record<OccurrenceStatus, string> = { Aberta: 'Aberta', Resolvida: 'Resolvida', Cancelada: 'Cancelada' }

export const MAINTENANCE_REQUESTERS = ['Locatario', 'Proprietario', 'Imobiliaria'] as const
export const maintenanceRequesterSchema = z.enum(MAINTENANCE_REQUESTERS)
export type MaintenanceRequester = z.infer<typeof maintenanceRequesterSchema>
export const MAINTENANCE_REQUESTER_LABEL: Record<MaintenanceRequester, string> = { Locatario: 'Locatário', Proprietario: 'Proprietário', Imobiliaria: 'Imobiliária' }

export const MAINTENANCE_PRIORITIES = ['Baixa', 'Media', 'Alta', 'Urgente'] as const
export const maintenancePrioritySchema = z.enum(MAINTENANCE_PRIORITIES)
export type MaintenancePriority = z.infer<typeof maintenancePrioritySchema>
export const MAINTENANCE_PRIORITY_LABEL: Record<MaintenancePriority, string> = { Baixa: 'Baixa', Media: 'Média', Alta: 'Alta', Urgente: 'Urgente' }

export const MAINTENANCE_STATUSES = ['Aberta', 'EmAnalise', 'Aprovada', 'EmExecucao', 'Concluida', 'Cancelada'] as const
export const maintenanceStatusSchema = z.enum(MAINTENANCE_STATUSES)
export type MaintenanceStatus = z.infer<typeof maintenanceStatusSchema>
export const MAINTENANCE_STATUS_LABEL: Record<MaintenanceStatus, string> = {
  Aberta: 'Aberta',
  EmAnalise: 'Em análise',
  Aprovada: 'Aprovada',
  EmExecucao: 'Em execução',
  Concluida: 'Concluída',
  Cancelada: 'Cancelada',
}
export const isOpenMaintenance = (s: MaintenanceStatus) => s !== 'Concluida' && s !== 'Cancelada'

/** Próximas situações permitidas (MaintenanceRequest.CanTransition). */
export function maintenanceTransitions(status: MaintenanceStatus): MaintenanceStatus[] {
  const next: Partial<Record<MaintenanceStatus, MaintenanceStatus>> = {
    Aberta: 'EmAnalise',
    EmAnalise: 'Aprovada',
    Aprovada: 'EmExecucao',
    EmExecucao: 'Concluida',
  }
  if (!isOpenMaintenance(status)) return []
  const forward = next[status]
  return forward ? [forward, 'Cancelada'] : ['Cancelada']
}
/** Aprovação e conclusão exigem custo e quem paga. */
export const maintenanceNeedsCost = (s: MaintenanceStatus) => s === 'Aprovada' || s === 'Concluida'

export const maintenanceChargeToSchema = z.enum(['Proprietario', 'Locatario', 'Imobiliaria'])
export type MaintenanceChargeTo = z.infer<typeof maintenanceChargeToSchema>
export const MAINTENANCE_CHARGE_TO_LABEL: Record<MaintenanceChargeTo, string> = { Proprietario: 'Proprietário', Locatario: 'Locatário', Imobiliaria: 'Imobiliária' }

export const chargePreviewStateSchema = z.enum(['Nova', 'JaGerada', 'ForaDaVigencia'])
export type ChargePreviewState = z.infer<typeof chargePreviewStateSchema>
export const CHARGE_PREVIEW_STATE_LABEL: Record<ChargePreviewState, string> = { Nova: 'Será gerada', JaGerada: 'Já gerada', ForaDaVigencia: 'Fora da vigência' }

// ---------------- Contratos ----------------

export const adjustmentIndexSchema = z.object({ id: z.number(), code: z.string(), name: z.string(), description: z.string().nullable() })
export type AdjustmentIndex = z.infer<typeof adjustmentIndexSchema>

export const contractListItemSchema = z.object({
  id: z.number(),
  code: z.string(),
  status: contractStatusSchema,
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  tenantName: z.string().nullable(),
  landlordName: z.string().nullable(),
  startDate: z.string(),
  endDate: z.string(),
  terminatedAt: z.string().nullable(),
  currentRent: z.number(),
  dueDay: z.number(),
  nextAdjustmentDate: z.string(),
  brokerId: z.number(),
  brokerName: z.string(),
  version: z.number(),
})
export type ContractListItem = z.infer<typeof contractListItemSchema>

export const contractPartySchema = z.object({
  id: z.number(),
  role: partyRoleSchema,
  clientId: z.number().nullable(),
  ownerId: z.number().nullable(),
  name: z.string(),
  documentMasked: z.string().nullable(),
  sharePercent: z.number().nullable(),
  isPrimary: z.boolean(),
  startDate: z.string(),
  endDate: z.string().nullable(),
})
export type ContractParty = z.infer<typeof contractPartySchema>

export const guaranteeSchema = z.object({
  id: z.number(),
  type: guaranteeTypeSchema,
  amount: z.number().nullable(),
  guarantorClientId: z.number().nullable(),
  guarantorName: z.string().nullable(),
  insurer: z.string().nullable(),
  policyNumber: z.string().nullable(),
  validFrom: z.string(),
  validTo: z.string().nullable(),
  status: guaranteeStatusSchema,
  notes: z.string().nullable(),
  expiresSoon: z.boolean(),
})
export type Guarantee = z.infer<typeof guaranteeSchema>

export const contractDetailSchema = z.object({
  id: z.number(),
  code: z.string(),
  status: contractStatusSchema,
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  propertyAddress: z.string(),
  offerId: z.number().nullable(),
  offerStatus: offerStatusSchema.nullable(),
  negotiationId: z.number().nullable(),
  negotiationCode: z.string().nullable(),
  brokerId: z.number(),
  brokerName: z.string(),
  startDate: z.string(),
  endDate: z.string(),
  initialRent: z.number(),
  currentRent: z.number(),
  dueDay: z.number(),
  adjustmentIndexId: z.number(),
  adjustmentIndexName: z.string(),
  adjustmentPeriodMonths: z.number(),
  nextAdjustmentDate: z.string(),
  lateFeePercent: z.number(),
  interestPercentMonthly: z.number(),
  adminFeePercent: z.number(),
  proRata: z.boolean(),
  tenantPaysCondo: z.boolean(),
  tenantPaysIptu: z.boolean(),
  condoAmount: z.number().nullable(),
  iptuMonthlyAmount: z.number().nullable(),
  notes: z.string().nullable(),
  signedAt: z.string().nullable(),
  activatedAt: z.string().nullable(),
  terminatedAt: z.string().nullable(),
  terminationReason: z.string().nullable(),
  parties: z.array(contractPartySchema),
  guarantees: z.array(guaranteeSchema),
  financial: z.object({ openCharges: z.number(), overdueCharges: z.number(), openBalance: z.number(), overdueBalance: z.number() }),
  pendingAdjustmentId: z.number().nullable(),
  pendingAdjustmentStatus: adjustmentStatusSchema.nullable(),
  createdAt: z.string(),
  version: z.number(),
})
export type ContractDetail = z.infer<typeof contractDetailSchema>

export const contractPrefillSchema = z.object({
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  offerId: z.number().nullable(),
  offerPrice: z.number().nullable(),
  negotiationId: z.number().nullable(),
  negotiationCode: z.string().nullable(),
  brokerId: z.number().nullable(),
  brokerName: z.string().nullable(),
  suggestedRent: z.number().nullable(),
  lateFeePercent: z.number(),
  interestPercentMonthly: z.number(),
  parties: z.array(contractPartySchema),
  warnings: z.array(z.string()),
})
export type ContractPrefill = z.infer<typeof contractPrefillSchema>

export const contractOfferOptionSchema = z.object({
  offerId: z.number(),
  propertyId: z.number(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  district: z.string().nullable(),
  city: z.string().nullable(),
  price: z.number(),
  status: offerStatusSchema,
})
export type ContractOfferOption = z.infer<typeof contractOfferOptionSchema>

export interface ContractListParams {
  search: string
  status: ContractStatus | null
  page: number
  pageSize: number
}

export interface ContractPartyBody {
  role: PartyRole
  clientId: number | null
  ownerId: number | null
  sharePercent: number | null
  isPrimary: boolean
}

export interface ContractBody {
  propertyId: number
  offerId: number | null
  negotiationId: number | null
  brokerId: number | null
  startDate: string
  endDate: string
  initialRent: number
  dueDay: number
  adjustmentIndexId: number
  adjustmentPeriodMonths: number
  lateFeePercent: number | null
  interestPercentMonthly: number | null
  adminFeePercent: number
  proRata: boolean
  tenantPaysCondo: boolean
  tenantPaysIptu: boolean
  condoAmount: number | null
  iptuMonthlyAmount: number | null
  notes: string | null
  parties: ContractPartyBody[] | null
  version: number | null
}

export interface GuaranteeBody {
  type: GuaranteeType
  amount: number | null
  guarantorClientId: number | null
  insurer: string | null
  policyNumber: string | null
  validFrom: string
  validTo: string | null
  notes: string | null
  version: number
}

// ---------------- Ocorrências ----------------

export const occurrenceSchema = z.object({
  id: z.number(),
  contractId: z.number(),
  type: occurrenceTypeSchema,
  description: z.string(),
  occurredOn: z.string(),
  status: occurrenceStatusSchema,
  responsibleUserId: z.number().nullable(),
  responsibleUserName: z.string().nullable(),
  resolution: z.string().nullable(),
  createdAt: z.string(),
  createdByName: z.string().nullable(),
  version: z.number(),
})
export type Occurrence = z.infer<typeof occurrenceSchema>

// ---------------- Cobranças e pagamentos ----------------

export const chargeListItemSchema = z.object({
  id: z.number(),
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  tenantName: z.string().nullable(),
  competence: z.string(),
  dueDate: z.string(),
  status: chargeStatusSchema,
  totalAmount: z.number(),
  paidAmount: z.number(),
  balance: z.number(),
  isOverdue: z.boolean(),
  daysOverdue: z.number(),
  version: z.number(),
})
export type ChargeListItem = z.infer<typeof chargeListItemSchema>

export const chargePreviewItemSchema = z.object({
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  tenantName: z.string().nullable(),
  state: chargePreviewStateSchema,
  dueDate: z.string(),
  items: z.array(z.object({ type: chargeItemTypeSchema, description: z.string(), amount: z.number() })),
  total: z.number(),
  existingChargeId: z.number().nullable(),
})
export type ChargePreviewItem = z.infer<typeof chargePreviewItemSchema>

export const chargeGenerationResultSchema = z.object({
  batchId: z.string(),
  competence: z.string(),
  created: z.array(chargeListItemSchema),
  skipped: z.array(z.object({ contractId: z.number(), contractCode: z.string(), reason: z.string() })),
})
export type ChargeGenerationResult = z.infer<typeof chargeGenerationResultSchema>

export const chargeItemSchema = z.object({
  id: z.number(),
  type: chargeItemTypeSchema,
  description: z.string(),
  amount: z.number(),
  beneficiary: chargeBeneficiarySchema,
  adminFeeApplies: z.boolean(),
  allocated: z.number(),
  createdAt: z.string(),
  createdByName: z.string().nullable(),
})
export type ChargeItem = z.infer<typeof chargeItemSchema>

export const paymentSchema = z.object({
  id: z.number(),
  kind: paymentKindSchema,
  paymentDate: z.string(),
  amount: z.number(),
  method: rentalPaymentMethodSchema,
  reference: z.string().nullable(),
  notes: z.string().nullable(),
  reversesPaymentId: z.number().nullable(),
  reversalReason: z.string().nullable(),
  reversed: z.boolean(),
  transferred: z.boolean(),
  lateChargesWaived: z.boolean(),
  waiverReason: z.string().nullable(),
  allocations: z.array(z.object({ chargeItemId: z.number(), itemDescription: z.string(), amount: z.number() })),
  createdAt: z.string(),
  createdByName: z.string().nullable(),
})
export type Payment = z.infer<typeof paymentSchema>

export const chargeDetailSchema = z.object({
  id: z.number(),
  contractId: z.number(),
  contractCode: z.string(),
  contractStatus: contractStatusSchema,
  propertyCode: z.string(),
  propertyTitle: z.string(),
  tenantName: z.string().nullable(),
  competence: z.string(),
  dueDate: z.string(),
  status: chargeStatusSchema,
  totalAmount: z.number(),
  paidAmount: z.number(),
  balance: z.number(),
  isOverdue: z.boolean(),
  daysOverdue: z.number(),
  lateFeePercent: z.number(),
  interestPercentMonthly: z.number(),
  interestAccruedUntil: z.string().nullable(),
  issuedAt: z.string(),
  generationBatchId: z.string(),
  cancelledAt: z.string().nullable(),
  cancelReason: z.string().nullable(),
  items: z.array(chargeItemSchema),
  payments: z.array(paymentSchema),
  version: z.number(),
})
export type ChargeDetail = z.infer<typeof chargeDetailSchema>

export const paymentPreviewSchema = z.object({
  paymentDate: z.string(),
  daysLate: z.number(),
  principal: z.number(),
  lateFee: z.number(),
  interest: z.number(),
  balance: z.number(),
  totalDue: z.number(),
  lateFeeAlreadyApplied: z.boolean(),
})
export type PaymentPreview = z.infer<typeof paymentPreviewSchema>

export interface ChargeListParams {
  search: string
  status: ChargeStatus | null
  contractId: number | null
  competence: string | null
  overdueOnly: boolean
  openOnly: boolean
  page: number
  pageSize: number
}

export interface ChargeExtraBody {
  contractId: number
  type: 'TaxaExtra' | 'Desconto'
  description: string
  amount: number
}

export interface PaymentBody {
  paymentDate: string
  amount: number
  method: RentalPaymentMethod
  reference: string | null
  notes: string | null
  idempotencyKey: string
  expectedLateFee: number | null
  expectedInterest: number | null
  waiveLateCharges: boolean
  waiverReason: string | null
}

// ---------------- Reajustes ----------------

export const adjustmentDueItemSchema = z.object({
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  tenantName: z.string().nullable(),
  contractStatus: contractStatusSchema,
  currentRent: z.number(),
  nextAdjustmentDate: z.string(),
  adjustmentIndexId: z.number(),
  adjustmentIndexName: z.string(),
  daysUntil: z.number(),
  pendingAdjustmentId: z.number().nullable(),
  pendingStatus: adjustmentStatusSchema.nullable(),
})
export type AdjustmentDueItem = z.infer<typeof adjustmentDueItemSchema>

export const adjustmentSchema = z.object({
  id: z.number(),
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  adjustmentIndexId: z.number(),
  adjustmentIndexName: z.string(),
  baseDate: z.string(),
  referencePeriod: z.string(),
  percent: z.number(),
  source: z.string(),
  previousRent: z.number(),
  newRent: z.number(),
  effectiveCompetence: z.string(),
  status: adjustmentStatusSchema,
  proposedById: z.number(),
  proposedByName: z.string(),
  proposedAt: z.string(),
  approvedById: z.number().nullable(),
  approvedByName: z.string().nullable(),
  approvedAt: z.string().nullable(),
  appliedAt: z.string().nullable(),
  rejectionReason: z.string().nullable(),
  version: z.number(),
})
export type Adjustment = z.infer<typeof adjustmentSchema>

export interface AdjustmentListParams {
  contractId: number | null
  status: AdjustmentStatus | null
  page: number
  pageSize: number
}

export interface AdjustmentProposeBody {
  contractId: number
  adjustmentIndexId: number | null
  baseDate: string
  referencePeriod: string
  percent: number
  source: string
  effectiveCompetence: string | null
  confirmNegative: boolean
}

/** Novo aluguel exibido na proposta: mesma regra do domínio (2 casas, AwayFromZero). */
export function adjustedRent(rent: number, percent: number): number {
  const raw = (rent * (100 + percent)) / 100
  const sign = raw < 0 ? -1 : 1
  return (sign * Math.round(Math.abs(raw) * 100 + Number.EPSILON)) / 100
}

// ---------------- Repasses ----------------

export const transferPreviewItemSchema = z.object({
  ownerId: z.number(),
  ownerName: z.string(),
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  items: z.number(),
  periodStart: z.string(),
  periodEnd: z.string(),
  grossAmount: z.number(),
  adminFeeAmount: z.number(),
  netAmount: z.number(),
})
export type TransferPreviewItem = z.infer<typeof transferPreviewItemSchema>

export const transferListItemSchema = z.object({
  id: z.number(),
  code: z.string(),
  ownerId: z.number(),
  ownerName: z.string(),
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  periodStart: z.string(),
  periodEnd: z.string(),
  grossAmount: z.number(),
  adminFeeAmount: z.number(),
  deductionsAmount: z.number(),
  netAmount: z.number(),
  status: transferStatusSchema,
  paidAt: z.string().nullable(),
  createdAt: z.string(),
  version: z.number(),
})
export type TransferListItem = z.infer<typeof transferListItemSchema>

export const transferDetailSchema = z.object({
  id: z.number(),
  code: z.string(),
  ownerId: z.number(),
  ownerName: z.string(),
  contractId: z.number(),
  contractCode: z.string(),
  propertyCode: z.string(),
  propertyTitle: z.string(),
  periodStart: z.string(),
  periodEnd: z.string(),
  grossAmount: z.number(),
  adminFeeAmount: z.number(),
  deductionsAmount: z.number(),
  netAmount: z.number(),
  status: transferStatusSchema,
  beneficiary: z.object({
    name: z.string(),
    documentMasked: z.string(),
    bankName: z.string().nullable(),
    bankBranch: z.string().nullable(),
    bankAccountMasked: z.string().nullable(),
    bankAccountType: z.string().nullable(),
    pixKeyMasked: z.string().nullable(),
  }),
  approvedByName: z.string().nullable(),
  approvedAt: z.string().nullable(),
  paidAt: z.string().nullable(),
  paymentReference: z.string().nullable(),
  cancelledAt: z.string().nullable(),
  cancelReason: z.string().nullable(),
  items: z.array(
    z.object({
      id: z.number(),
      allocationId: z.number(),
      chargeId: z.number(),
      competence: z.string(),
      itemDescription: z.string(),
      itemType: chargeItemTypeSchema,
      paymentDate: z.string(),
      sharePercent: z.number(),
      grossAmount: z.number(),
      adminFeeAmount: z.number(),
    }),
  ),
  deductions: z.array(
    z.object({
      id: z.number(),
      type: deductionTypeSchema,
      description: z.string(),
      amount: z.number(),
      maintenanceRequestId: z.number().nullable(),
      maintenanceCode: z.string().nullable(),
      authorizedByName: z.string(),
      authorizedAt: z.string(),
    }),
  ),
  createdAt: z.string(),
  version: z.number(),
})
export type TransferDetail = z.infer<typeof transferDetailSchema>

export const transferCalculationResultSchema = z.object({ created: z.array(transferListItemSchema), skippedContracts: z.number() })
export type TransferCalculationResult = z.infer<typeof transferCalculationResultSchema>

export interface TransferListParams {
  status: TransferStatus | null
  contractId: number | null
  page: number
  pageSize: number
}

export interface TransferRequestBody {
  periodEnd: string
  ownerId: number | null
  contractId: number | null
}

// ---------------- Manutenções ----------------

export const maintenanceListItemSchema = z.object({
  id: z.number(),
  code: z.string(),
  title: z.string(),
  propertyId: z.number(),
  propertyCode: z.string(),
  contractId: z.number().nullable(),
  contractCode: z.string().nullable(),
  requestedByType: maintenanceRequesterSchema,
  requesterName: z.string(),
  priority: maintenancePrioritySchema,
  status: maintenanceStatusSchema,
  costAmount: z.number().nullable(),
  chargeTo: maintenanceChargeToSchema.nullable(),
  responsibleUserId: z.number().nullable(),
  responsibleUserName: z.string().nullable(),
  createdAt: z.string(),
  version: z.number(),
})
export type MaintenanceListItem = z.infer<typeof maintenanceListItemSchema>

export const maintenanceDetailSchema = maintenanceListItemSchema.extend({
  description: z.string(),
  propertyTitle: z.string(),
  completedAt: z.string().nullable(),
  deductedInTransferCode: z.string().nullable(),
  events: z.array(
    z.object({
      id: z.number(),
      fromStatus: maintenanceStatusSchema.nullable(),
      toStatus: maintenanceStatusSchema,
      comment: z.string().nullable(),
      createdAt: z.string(),
      createdByName: z.string().nullable(),
    }),
  ),
})
export type MaintenanceDetail = z.infer<typeof maintenanceDetailSchema>

export interface MaintenanceListParams {
  search: string
  status: MaintenanceStatus | null
  priority: MaintenancePriority | null
  contractId: number | null
  openOnly: boolean
  page: number
  pageSize: number
}

export interface MaintenanceBody {
  propertyId: number
  contractId: number | null
  requestedByType: MaintenanceRequester
  requesterName: string
  title: string
  description: string
  priority: MaintenancePriority
  responsibleUserId: number | null
  version: number | null
}

// ---------------- Utilidades de data civil ----------------

/** Primeiro dia do mês ("aaaa-mm-01") de uma data civil "aaaa-mm-dd" ou "aaaa-mm". */
export function monthStart(value: string): string {
  return `${value.slice(0, 7)}-01`
}

/** Competência "aaaa-mm-01" exibida como "mm/aaaa". */
export function formatCompetence(value: string | null | undefined): string {
  if (!value) return '—'
  const [y, m] = value.split('-')
  return y && m ? `${m}/${y}` : '—'
}

/** Data civil de hoje no fuso de exibição (America/Sao_Paulo), no formato "aaaa-mm-dd". */
export function todayCivil(now: Date = new Date()): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'America/Sao_Paulo', year: 'numeric', month: '2-digit', day: '2-digit' }).format(now)
}

function parseCivil(value: string): [number, number, number] {
  const [y = 0, m = 1, d = 1] = value.slice(0, 10).split('-').map(Number)
  return [y, m, d]
}

function toCivil(date: Date): string {
  return date.toISOString().slice(0, 10)
}

/** Soma meses a uma data civil, limitando ao último dia do mês (mesma regra do DateOnly.AddMonths). */
export function addMonthsCivil(value: string, months: number): string {
  const [y, m, d] = parseCivil(value)
  const target = new Date(Date.UTC(y, m - 1 + months, 1))
  const lastDay = new Date(Date.UTC(target.getUTCFullYear(), target.getUTCMonth() + 1, 0)).getUTCDate()
  target.setUTCDate(Math.min(d, lastDay))
  return toCivil(target)
}

/** Soma dias a uma data civil. */
export function addDaysCivil(value: string, days: number): string {
  const [y, m, d] = parseCivil(value)
  return toCivil(new Date(Date.UTC(y, m - 1, d + days)))
}
