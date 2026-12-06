import { z } from 'zod'
import { leadSourceSchema } from '@/features/commercial/schemas'
import { contractStatusSchema, paymentKindSchema, rentalPaymentMethodSchema, transferStatusSchema } from '@/features/rentals/schemas'
import { pagedResultSchema } from '@/lib/paging'

/** Espelha Application/Reports/ReportDtos.cs. */

const money = z.number()

export const financialOverviewSchema = z.object({
  from: z.string(),
  to: z.string(),
  today: z.string(),
  months: z.array(
    z.object({ month: z.string(), expected: money, received: money, rentReceived: money, adminFees: money, transferred: money }),
  ),
  totals: z.object({
    expected: money,
    received: money,
    rentReceived: money,
    adminFees: money,
    transferred: money,
    overdueCount: z.number().int(),
    overdueAmount: money,
    pendingTransfers: z.number().int(),
    pendingTransfersAmount: money,
  }),
})
export type FinancialOverview = z.infer<typeof financialOverviewSchema>

export const receiptsReportSchema = z.object({
  from: z.string(),
  to: z.string(),
  received: money,
  reversed: money,
  net: money,
  rows: pagedResultSchema(
    z.object({
      paymentId: z.number().int(),
      paymentDate: z.string(),
      kind: paymentKindSchema,
      amount: money,
      method: rentalPaymentMethodSchema,
      reference: z.string().nullable(),
      chargeId: z.number().int(),
      competence: z.string(),
      contractId: z.number().int(),
      contractCode: z.string(),
      propertyCode: z.string(),
      tenantName: z.string().nullable(),
    }),
  ),
})
export type ReceiptsReport = z.infer<typeof receiptsReportSchema>
export type ReceiptRow = ReceiptsReport['rows']['items'][number]

export const AGING_BUCKETS = ['Ate30', 'De31a60', 'De61a90', 'Acima90'] as const
export const agingBucketSchema = z.enum(AGING_BUCKETS)
export type AgingBucket = z.infer<typeof agingBucketSchema>
export const AGING_BUCKET_LABEL: Record<AgingBucket, string> = {
  Ate30: '1 a 30 dias',
  De31a60: '31 a 60 dias',
  De61a90: '61 a 90 dias',
  Acima90: 'Mais de 90 dias',
}

export const delinquencyReportSchema = z.object({
  today: z.string(),
  buckets: z.array(z.object({ bucket: agingBucketSchema, count: z.number().int(), balance: money })),
  count: z.number().int(),
  balance: money,
  rows: pagedResultSchema(
    z.object({
      chargeId: z.number().int(),
      contractId: z.number().int(),
      contractCode: z.string(),
      propertyCode: z.string(),
      tenantName: z.string().nullable(),
      competence: z.string(),
      dueDate: z.string(),
      daysOverdue: z.number().int(),
      totalAmount: money,
      paidAmount: money,
      balance: money,
    }),
  ),
})
export type DelinquencyReport = z.infer<typeof delinquencyReportSchema>
export type DelinquencyRow = DelinquencyReport['rows']['items'][number]

export const contractsReportSchema = z.object({
  today: z.string(),
  active: z.number().int(),
  expiring30: z.number().int(),
  expiring60: z.number().int(),
  expiring90: z.number().int(),
  monthlyRent: money,
  rows: pagedResultSchema(
    z.object({
      id: z.number().int(),
      code: z.string(),
      status: contractStatusSchema,
      propertyCode: z.string(),
      propertyTitle: z.string(),
      tenantName: z.string().nullable(),
      startDate: z.string(),
      endDate: z.string(),
      daysToEnd: z.number().int(),
      currentRent: money,
      nextAdjustmentDate: z.string(),
    }),
  ),
})
export type ContractsReport = z.infer<typeof contractsReportSchema>
export type ContractReportRow = ContractsReport['rows']['items'][number]

export const adjustmentsReportSchema = z.object({
  from: z.string(),
  to: z.string(),
  applied: z.number().int(),
  monthlyIncrease: money,
  pending: z.number().int(),
  overdueWithoutProposal: z.number().int(),
  rows: pagedResultSchema(
    z.object({
      id: z.number().int(),
      contractId: z.number().int(),
      contractCode: z.string(),
      propertyCode: z.string(),
      indexName: z.string(),
      percent: z.number(),
      previousRent: money,
      newRent: money,
      effectiveCompetence: z.string(),
      appliedAt: z.string(),
    }),
  ),
})
export type AdjustmentsReport = z.infer<typeof adjustmentsReportSchema>
export type AdjustmentReportRow = AdjustmentsReport['rows']['items'][number]

export const TRANSFER_VIEWS = ['Pendentes', 'Pagos'] as const
export const transferViewSchema = z.enum(TRANSFER_VIEWS)
export type TransferView = z.infer<typeof transferViewSchema>

export const transfersReportSchema = z.object({
  view: transferViewSchema,
  from: z.string().nullable(),
  to: z.string().nullable(),
  count: z.number().int(),
  grossAmount: money,
  adminFeeAmount: money,
  deductionsAmount: money,
  netAmount: money,
  rows: pagedResultSchema(
    z.object({
      id: z.number().int(),
      code: z.string(),
      ownerName: z.string(),
      contractId: z.number().int(),
      contractCode: z.string(),
      propertyCode: z.string(),
      periodStart: z.string(),
      periodEnd: z.string(),
      grossAmount: money,
      adminFeeAmount: money,
      deductionsAmount: money,
      netAmount: money,
      status: transferStatusSchema,
      paidAt: z.string().nullable(),
    }),
  ),
})
export type TransfersReport = z.infer<typeof transfersReportSchema>
export type TransferReportRow = TransfersReport['rows']['items'][number]

export const commercialReportSchema = z.object({
  from: z.string(),
  to: z.string(),
  brokers: z.array(
    z.object({
      brokerId: z.number().int(),
      brokerName: z.string(),
      leadsReceived: z.number().int(),
      leadsWon: z.number().int(),
      leadsLost: z.number().int(),
      negotiationsOpened: z.number().int(),
      negotiationsWon: z.number().int(),
      negotiationsLost: z.number().int(),
      wonAmount: money,
      visitsDone: z.number().int(),
    }),
  ),
  sources: z.array(z.object({ source: leadSourceSchema, leads: z.number().int(), won: z.number().int() })),
})
export type CommercialReport = z.infer<typeof commercialReportSchema>

/** Período civil (aaaa-mm-dd); vazio = padrão do servidor (mês corrente até hoje). */
export interface PeriodParams {
  from: string | null
  to: string | null
  page: number
  pageSize: number
}
