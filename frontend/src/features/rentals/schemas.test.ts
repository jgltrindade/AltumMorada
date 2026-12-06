import { describe, expect, it } from 'vitest'
import { partiesToBody, readMoney, type PartyRow } from './forms'
import {
  addDaysCivil,
  addMonthsCivil,
  adjustedRent,
  chargeDetailSchema,
  formatCompetence,
  maintenanceTransitions,
  monthStart,
  todayCivil,
  transferDetailSchema,
} from './schemas'

const row = (over: Partial<PartyRow>): PartyRow => ({ key: Math.random().toString(), role: 'Locador', clientId: null, ownerId: 1, name: 'A', share: '', isPrimary: false, ...over })

describe('rentals/schemas', () => {
  it('calcula o novo aluguel com arredondamento comercial (2 casas, AwayFromZero)', () => {
    expect(adjustedRent(2000, 4.5)).toBe(2090)
    expect(adjustedRent(1234.56, 3.123456)).toBe(1273.12)
    expect(adjustedRent(1000.01, 0.05)).toBe(1000.51)
    expect(adjustedRent(1500, -1.25)).toBe(1481.25)
  })

  it('soma meses e dias em datas civis respeitando o fim do mês', () => {
    expect(addMonthsCivil('2026-01-31', 1)).toBe('2026-02-28')
    expect(addMonthsCivil('2024-01-31', 1)).toBe('2024-02-29')
    expect(addMonthsCivil('2026-12-06', 30)).toBe('2029-06-06')
    expect(addDaysCivil('2029-06-06', -1)).toBe('2029-06-05')
    expect(addDaysCivil('2026-03-01', -1)).toBe('2026-02-28')
  })

  it('normaliza e exibe competências', () => {
    expect(monthStart('2026-12')).toBe('2026-12-01')
    expect(monthStart('2026-12-17')).toBe('2026-12-01')
    expect(formatCompetence('2026-12-01')).toBe('12/2026')
    expect(formatCompetence(null)).toBe('—')
  })

  it('usa a data civil de São Paulo (não a UTC) para "hoje"', () => {
    // 02:30 UTC de 07/12 ainda é 06/12 em São Paulo (UTC−3).
    expect(todayCivil(new Date('2026-12-07T02:30:00Z'))).toBe('2026-12-06')
  })

  it('segue o fluxo de manutenção do domínio', () => {
    expect(maintenanceTransitions('Aberta')).toEqual(['EmAnalise', 'Cancelada'])
    expect(maintenanceTransitions('EmExecucao')).toEqual(['Concluida', 'Cancelada'])
    expect(maintenanceTransitions('Concluida')).toEqual([])
    expect(maintenanceTransitions('Cancelada')).toEqual([])
  })

  it('valida a cobrança devolvida pela API', () => {
    const charge = {
      id: 1, contractId: 2, contractCode: 'CT-2026-0001', contractStatus: 'Ativo', propertyCode: 'IM-000001', propertyTitle: 'Apto', tenantName: 'Ana',
      competence: '2026-12-01', dueDate: '2026-12-10', status: 'ParcialmentePaga', totalAmount: 2300, paidAmount: 1000, balance: 1300, isOverdue: false,
      daysOverdue: 0, lateFeePercent: 10, interestPercentMonthly: 1, interestAccruedUntil: null, issuedAt: '2026-12-01T12:00:00Z',
      generationBatchId: '7c9e6679-7425-40de-944b-e07fc1f90ae7', cancelledAt: null, cancelReason: null,
      items: [{ id: 5, type: 'Aluguel', description: 'Aluguel 12/2026', amount: 2300, beneficiary: 'Proprietario', adminFeeApplies: true, allocated: 1000, createdAt: '2026-12-01T12:00:00Z', createdByName: null }],
      payments: [{ id: 9, kind: 'Pagamento', paymentDate: '2026-12-05', amount: 1000, method: 'Pix', reference: null, notes: null, reversesPaymentId: null, reversalReason: null,
        reversed: false, transferred: false, lateChargesWaived: false, waiverReason: null, allocations: [{ chargeItemId: 5, itemDescription: 'Aluguel 12/2026', amount: 1000 }],
        createdAt: '2026-12-05T13:00:00Z', createdByName: 'Gerente' }],
      version: 3,
    }
    expect(chargeDetailSchema.parse(charge).payments[0]?.method).toBe('Pix')
    expect(() => chargeDetailSchema.parse({ ...charge, status: 'Quitada' })).toThrow()
  })

  it('valida o extrato de repasse com dados bancários mascarados', () => {
    const transfer = {
      id: 1, code: 'RP-000001', ownerId: 3, ownerName: 'Bruno', contractId: 2, contractCode: 'CT-2026-0001', propertyCode: 'IM-000001', propertyTitle: 'Apto',
      periodStart: '2026-12-05', periodEnd: '2026-12-05', grossAmount: 1380, adminFeeAmount: 120, deductionsAmount: 0, netAmount: 1260, status: 'Calculado',
      beneficiary: { name: 'Bruno', documentMasked: '***.456.789-**', bankName: 'Banco', bankBranch: '0001', bankAccountMasked: '****-1', bankAccountType: 'Corrente', pixKeyMasked: null },
      approvedByName: null, approvedAt: null, paidAt: null, paymentReference: null, cancelledAt: null, cancelReason: null,
      items: [{ id: 1, allocationId: 4, chargeId: 1, competence: '2026-12-01', itemDescription: 'Aluguel', itemType: 'Aluguel', paymentDate: '2026-12-05', sharePercent: 60, grossAmount: 1380, adminFeeAmount: 120 }],
      deductions: [], createdAt: '2026-12-06T12:00:00Z', version: 1,
    }
    expect(transferDetailSchema.parse(transfer).netAmount).toBe(1260)
  })
})

describe('rentals/forms', () => {
  it('lê valores monetários em pt-BR com até 2 casas', () => {
    expect(readMoney('1.234,56')).toBe(1234.56)
    expect(readMoney('R$ 10')).toBe(10)
    expect(readMoney('10,123')).toMatch(/inválido/)
    expect(readMoney('')).toBe('Obrigatório.')
    expect(readMoney('', { required: false })).toBeNull()
    expect(readMoney('-5')).toMatch(/negativo/)
    expect(readMoney('-5', { allowNegative: true })).toBe(-5)
    expect(readMoney('0')).toMatch(/diferente de zero/)
    expect(readMoney('0', { allowZero: true })).toBe(0)
  })

  it('exige participações dos locadores somando exatamente 100%', () => {
    const tenant = row({ role: 'Locatario', clientId: 7, ownerId: null, name: 'Ana', isPrimary: true })
    const ok = partiesToBody([row({ ownerId: 1, share: '33,3333' }), row({ ownerId: 2, share: '66,6667' }), tenant])
    expect('parties' in ok && ok.parties).toEqual([
      { role: 'Locador', clientId: null, ownerId: 1, sharePercent: 33.3333, isPrimary: false },
      { role: 'Locador', clientId: null, ownerId: 2, sharePercent: 66.6667, isPrimary: false },
      { role: 'Locatario', clientId: 7, ownerId: null, sharePercent: null, isPrimary: true },
    ])
    const short = partiesToBody([row({ ownerId: 1, share: '50' }), row({ ownerId: 2, share: '49,9999' })])
    expect('error' in short && short.error).toMatch(/exatamente 100%/)
    const tooPrecise = partiesToBody([row({ share: '100,00001' })])
    expect('error' in tooPrecise && tooPrecise.error).toMatch(/4 casas/)
  })
})
