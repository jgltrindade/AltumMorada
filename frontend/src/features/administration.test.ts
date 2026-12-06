import { describe, expect, it } from 'vitest'
import { auditActionLabel, auditEntityRoute, prettyChanges } from './audit/schemas'
import { ALERTS, dashboardSchema } from './dashboard/schemas'
import { companyFormSchema, presenceFormSchema, rentalsFormSchema, uploadsFormSchema } from './settings/schemas'

describe('auditoria', () => {
  it('traduz ações conhecidas e preserva as desconhecidas', () => {
    expect(auditActionLabel('PaymentReversed')).toBe('Pagamento estornado')
    expect(auditActionLabel('NovaAcao')).toBe('NovaAcao')
  })

  it('monta a rota do registro só para entidades com tela e id numérico', () => {
    expect(auditEntityRoute('RentalContract', '12')).toBe('/contratos/12')
    expect(auditEntityRoute('SystemSetting', 'presence')).toBeNull()
    expect(auditEntityRoute('Property', null)).toBeNull()
  })

  it('formata o JSON de alterações e tolera texto inválido', () => {
    expect(prettyChanges('{"a":1}')).toBe('{\n  "a": 1\n}')
    expect(prettyChanges('não é json')).toBe('não é json')
    expect(prettyChanges(null)).toBeNull()
  })
})

describe('dashboard', () => {
  it('aceita seções nulas (sem permissão) e descreve os alertas', () => {
    const parsed = dashboardSchema.parse({
      today: '2026-12-06',
      properties: null,
      leads: null,
      negotiations: null,
      rentals: null,
      financial: null,
      upcomingVisits: null,
      recentActivity: [],
      alerts: [{ code: 'charges_overdue', severity: 'danger', count: 2 }],
    })
    expect(parsed.alerts[0]?.count).toBe(2)
    expect(ALERTS.charges_overdue?.text(1)).toBe('1 cobrança em atraso')
    expect(ALERTS.charges_overdue?.text(3)).toBe('3 cobranças em atraso')
  })
})

describe('configurações', () => {
  const company = { name: 'Altum', legalName: '', cnpj: '', creci: '', phone: '', email: '', address: '' }

  it('valida CNPJ e e-mail opcionais da empresa', () => {
    expect(companyFormSchema.safeParse(company).success).toBe(true)
    expect(companyFormSchema.safeParse({ ...company, cnpj: '11.111.111/1111-11' }).success).toBe(false)
    expect(companyFormSchema.safeParse({ ...company, email: 'contato@' }).success).toBe(false)
    expect(companyFormSchema.safeParse({ ...company, name: ' ' }).success).toBe(false)
  })

  it('limita uploads ao teto do proxy e percentuais a 0–100', () => {
    expect(uploadsFormSchema.safeParse({ maxImageMb: '10', maxDocumentMb: '24', maxImagesPerProperty: '40' }).success).toBe(true)
    expect(uploadsFormSchema.safeParse({ maxImageMb: '10', maxDocumentMb: '30', maxImagesPerProperty: '40' }).success).toBe(false)
    expect(rentalsFormSchema.safeParse({ lateFeePercent: '10', interestPercentMonthly: '1,5' }).success).toBe(true)
    expect(rentalsFormSchema.safeParse({ lateFeePercent: '', interestPercentMonthly: '1' }).success).toBe(false)
  })

  it('aceita só URL http(s) sem parâmetros para a presença', () => {
    const base = { validityHours: '5', qrTtlMinutes: '5' }
    expect(presenceFormSchema.safeParse({ ...base, publicBaseUrl: '' }).success).toBe(true)
    expect(presenceFormSchema.safeParse({ ...base, publicBaseUrl: 'https://192.168.0.10' }).success).toBe(true)
    expect(presenceFormSchema.safeParse({ ...base, publicBaseUrl: 'ftp://intranet' }).success).toBe(false)
    expect(presenceFormSchema.safeParse({ ...base, publicBaseUrl: 'https://x/?a=1' }).success).toBe(false)
  })
})
