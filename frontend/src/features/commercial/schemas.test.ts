import { describe, expect, it } from 'vitest'
import {
  addDays,
  emptyLeadForm,
  leadFormSchema,
  leadFormToRequest,
  localDateTimeToUtc,
  negotiationTransitions,
  normalizePhone,
  proposalFormSchema,
  proposalTransitions,
  qrConfirmUrl,
  todaySaoPaulo,
  utcToLocalDateTime,
  visitPeriod,
  visitTransitions,
} from './schemas'

describe('leadFormSchema', () => {
  it('exige telefone ou e-mail', () => {
    const r = leadFormSchema.safeParse({ ...emptyLeadForm, name: 'Ana' })
    expect(r.success).toBe(false)
    expect(r.error?.issues.map((i) => i.path.join('.'))).toContain('phone')
  })

  it('aceita telefone com DDI 55 e valida faixa de preço', () => {
    expect(leadFormSchema.safeParse({ ...emptyLeadForm, name: 'Ana', phone: '+55 (11) 98888-7777' }).success).toBe(true)
    const r = leadFormSchema.safeParse({ ...emptyLeadForm, name: 'Ana', email: 'ana@x.com', priceMin: '500.000,00', priceMax: '400.000,00' })
    expect(r.error?.issues.map((i) => i.path.join('.'))).toEqual(['priceMax'])
  })

  it('converte para o corpo da API (e-mail minúsculo, valores numéricos, corretor opcional)', () => {
    const body = leadFormToRequest({ ...emptyLeadForm, name: ' Ana ', email: 'ANA@X.COM', priceMin: '1.234,50', assignedBrokerId: '7' })
    expect(body).toMatchObject({ name: 'Ana', email: 'ana@x.com', phone: null, priceMin: 1234.5, priceMax: null, assignedBrokerId: 7, propertyId: null })
  })
})

describe('normalizePhone', () => {
  it('remove máscara e DDI', () => {
    expect(normalizePhone('+55 11 98888-7777')).toBe('11988887777')
    expect(normalizePhone('(11) 3333-4444')).toBe('1133334444')
  })
})

describe('proposalFormSchema', () => {
  it('exige valor positivo e validade', () => {
    expect(proposalFormSchema.safeParse({ amount: '0', paymentMethod: 'AVista', validUntil: '2026-12-10', conditions: '' }).success).toBe(false)
    expect(proposalFormSchema.safeParse({ amount: '450.000,00', paymentMethod: 'AVista', validUntil: '', conditions: '' }).success).toBe(false)
    expect(proposalFormSchema.safeParse({ amount: '450.000,00', paymentMethod: 'AVista', validUntil: '2026-12-10', conditions: '' }).success).toBe(true)
  })
})

describe('horário de Brasília', () => {
  it('converte datetime-local ↔ UTC com offset fixo de -03:00', () => {
    expect(localDateTimeToUtc('2026-12-06T21:30')).toBe('2026-12-07T00:30:00.000Z')
    expect(utcToLocalDateTime('2026-12-07T00:30:00.000Z')).toBe('2026-12-06T21:30')
    expect(localDateTimeToUtc('06/12/2026 21:30')).toBeNull()
  })

  it('data civil de hoje considera a virada em Brasília', () => {
    expect(todaySaoPaulo(new Date('2026-12-07T02:59:00Z'))).toBe('2026-12-06')
    expect(todaySaoPaulo(new Date('2026-12-07T03:00:00Z'))).toBe('2026-12-07')
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01')
  })

  it('período da visita soma a duração ao início', () => {
    expect(visitPeriod({ start: '2026-12-10T09:00', durationMinutes: '90', notes: '' })).toEqual({
      scheduledStart: '2026-12-10T12:00:00.000Z',
      scheduledEnd: '2026-12-10T13:30:00.000Z',
    })
  })
})

describe('transições (espelham o domínio)', () => {
  it('negociação encerrada não tem transições', () => {
    expect(negotiationTransitions('Ganha')).toEqual([])
    expect(negotiationTransitions('Aberta')).toEqual(['EmAndamento', 'Perdida', 'Cancelada'])
  })

  it('proposta só é aceita depois de enviada', () => {
    expect(proposalTransitions('Rascunho')).not.toContain('Aceita')
    expect(proposalTransitions('ContraProposta')).toContain('Aceita')
    expect(proposalTransitions('Expirada')).toEqual([])
  })

  it('visita confirmada não volta a agendada', () => {
    expect(visitTransitions('Confirmada')).not.toContain('Confirmada')
    expect(visitTransitions('Realizada')).toEqual([])
    expect(visitTransitions('Agendada', false)).toEqual(['Confirmada', 'Cancelada'])
  })
})

describe('qrConfirmUrl', () => {
  it('prefere a URL do servidor e, sem ela, usa a origem com o token codificado', () => {
    expect(qrConfirmUrl('abc', 'https://altum.lan/presenca/confirmar?t=abc', 'http://x')).toBe('https://altum.lan/presenca/confirmar?t=abc')
    expect(qrConfirmUrl('a+b/c', null, 'https://altum.lan')).toBe('https://altum.lan/presenca/confirmar?t=a%2Bb%2Fc')
  })
})
