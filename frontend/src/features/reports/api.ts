import { toQueryString } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import {
  adjustmentsReportSchema,
  commercialReportSchema,
  contractsReportSchema,
  delinquencyReportSchema,
  financialOverviewSchema,
  receiptsReportSchema,
  transfersReportSchema,
  type AdjustmentsReport,
  type AgingBucket,
  type CommercialReport,
  type ContractsReport,
  type DelinquencyReport,
  type FinancialOverview,
  type PeriodParams,
  type ReceiptsReport,
  type TransferView,
  type TransfersReport,
} from './schemas'

const get = (path: string, signal?: AbortSignal) => apiRequest<unknown>(path, { signal })

export async function financialReport(from: string | null, to: string | null, signal?: AbortSignal): Promise<FinancialOverview> {
  return financialOverviewSchema.parse(await get(`/api/reports/financial${toQueryString({ from, to })}`, signal))
}

export async function receiptsReport(p: PeriodParams, signal?: AbortSignal): Promise<ReceiptsReport> {
  return receiptsReportSchema.parse(await get(`/api/reports/receipts${toQueryString({ ...p })}`, signal))
}

export async function delinquencyReport(bucket: AgingBucket | null, page: number, pageSize: number, signal?: AbortSignal): Promise<DelinquencyReport> {
  return delinquencyReportSchema.parse(await get(`/api/reports/delinquency${toQueryString({ bucket, page, pageSize })}`, signal))
}

export async function contractsReport(expiringWithinDays: number | null, page: number, pageSize: number, signal?: AbortSignal): Promise<ContractsReport> {
  return contractsReportSchema.parse(await get(`/api/reports/contracts${toQueryString({ expiringWithinDays, page, pageSize })}`, signal))
}

export async function adjustmentsReport(p: PeriodParams, signal?: AbortSignal): Promise<AdjustmentsReport> {
  return adjustmentsReportSchema.parse(await get(`/api/reports/adjustments${toQueryString({ ...p })}`, signal))
}

export async function transfersReport(view: TransferView, p: PeriodParams, signal?: AbortSignal): Promise<TransfersReport> {
  return transfersReportSchema.parse(await get(`/api/reports/transfers${toQueryString({ view, ...p })}`, signal))
}

export async function commercialReport(from: string | null, to: string | null, signal?: AbortSignal): Promise<CommercialReport> {
  return commercialReportSchema.parse(await get(`/api/reports/commercial${toQueryString({ from, to })}`, signal))
}
