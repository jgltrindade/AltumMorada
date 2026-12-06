import { keepPreviousData, useQuery } from '@tanstack/react-query'
import * as api from './api'
import type { AgingBucket, PeriodParams, TransferView } from './schemas'

export const reportKeys = {
  all: ['reports'] as const,
  financial: (from: string | null, to: string | null) => ['reports', 'financial', from, to] as const,
  receipts: (p: PeriodParams) => ['reports', 'receipts', p] as const,
  delinquency: (bucket: AgingBucket | null, page: number) => ['reports', 'delinquency', bucket, page] as const,
  contracts: (days: number | null, page: number) => ['reports', 'contracts', days, page] as const,
  adjustments: (p: PeriodParams) => ['reports', 'adjustments', p] as const,
  transfers: (view: TransferView, p: PeriodParams) => ['reports', 'transfers', view, p] as const,
  commercial: (from: string | null, to: string | null) => ['reports', 'commercial', from, to] as const,
}

const keep = { placeholderData: keepPreviousData }
export const REPORT_PAGE_SIZE = 20

export function useFinancialReport(from: string | null, to: string | null) {
  return useQuery({ queryKey: reportKeys.financial(from, to), queryFn: ({ signal }) => api.financialReport(from, to, signal), ...keep })
}

export function useReceiptsReport(p: PeriodParams) {
  return useQuery({ queryKey: reportKeys.receipts(p), queryFn: ({ signal }) => api.receiptsReport(p, signal), ...keep })
}

export function useDelinquencyReport(bucket: AgingBucket | null, page: number) {
  return useQuery({
    queryKey: reportKeys.delinquency(bucket, page),
    queryFn: ({ signal }) => api.delinquencyReport(bucket, page, REPORT_PAGE_SIZE, signal),
    ...keep,
  })
}

export function useContractsReport(days: number | null, page: number) {
  return useQuery({ queryKey: reportKeys.contracts(days, page), queryFn: ({ signal }) => api.contractsReport(days, page, REPORT_PAGE_SIZE, signal), ...keep })
}

export function useAdjustmentsReport(p: PeriodParams) {
  return useQuery({ queryKey: reportKeys.adjustments(p), queryFn: ({ signal }) => api.adjustmentsReport(p, signal), ...keep })
}

export function useTransfersReport(view: TransferView, p: PeriodParams) {
  return useQuery({ queryKey: reportKeys.transfers(view, p), queryFn: ({ signal }) => api.transfersReport(view, p, signal), ...keep })
}

export function useCommercialReport(from: string | null, to: string | null) {
  return useQuery({ queryKey: reportKeys.commercial(from, to), queryFn: ({ signal }) => api.commercialReport(from, to, signal), ...keep })
}
