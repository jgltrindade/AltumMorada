import { describe, expect, it } from 'vitest'
import { emptyOfferForm, emptyPropertyForm, offerFormSchema, offerFormToRequest, propertyFormSchema, summarizeShares, type OwnerShareRow } from './schemas'

const row = (ownerId: number, share: string): OwnerShareRow => ({ ownerId, ownerName: `P${ownerId}`, documentMasked: '***', share })

describe('summarizeShares', () => {
  it('composição completa quando todas informadas somam 100', () => {
    const s = summarizeShares([row(1, '33,3334'), row(2, '33,3333'), row(3, '33,3333')])
    expect(s).toMatchObject({ invalid: false, sum: 100, allInformed: true, complete: true, sumMismatch: false })
  })

  it('pendente quando há participação a definir (sem exigir soma)', () => {
    const s = summarizeShares([row(1, '60'), row(2, '')])
    expect(s).toMatchObject({ complete: false, sumMismatch: false, allInformed: false, sum: 60 })
  })

  it('aponta soma diferente de 100 e valores inválidos', () => {
    expect(summarizeShares([row(1, '50'), row(2, '40')]).sumMismatch).toBe(true)
    expect(summarizeShares([row(1, '0')]).invalid).toBe(true)
    expect(summarizeShares([row(1, '100,5')]).invalid).toBe(true)
    expect(summarizeShares([row(1, '10,12345')]).invalid).toBe(true)
  })

  it('sem proprietários não é completa', () => {
    expect(summarizeShares([])).toMatchObject({ complete: false, allInformed: false, sum: 0 })
  })
})

describe('offerFormSchema', () => {
  it('exige preço positivo com até 2 casas', () => {
    const base = emptyOfferForm('Locacao', null)
    expect(offerFormSchema.safeParse({ ...base, price: '' }).success).toBe(false)
    expect(offerFormSchema.safeParse({ ...base, price: '0' }).success).toBe(false)
    expect(offerFormSchema.safeParse({ ...base, price: '10,123' }).success).toBe(false)
    expect(offerFormSchema.safeParse({ ...base, price: '2.500,50' }).success).toBe(true)
  })

  it('não aceita fim antes do início', () => {
    const v = { ...emptyOfferForm('Venda', null), price: '100', startDate: '2026-12-10', endDate: '2026-12-01' }
    expect(offerFormSchema.safeParse(v).success).toBe(false)
  })

  it('converte o formulário para o DTO', () => {
    const body = offerFormToRequest({ ...emptyOfferForm('Venda', 7), price: '450.000,00', acceptsFinancing: 'sim', acceptsExchange: 'nao' })
    expect(body).toEqual({
      purpose: 'Venda', price: 450000, conditions: null, acceptsFinancing: true, acceptsExchange: false, startDate: null, endDate: null, responsibleBrokerId: 7,
    })
  })
})

describe('propertyFormSchema', () => {
  const valid = { ...emptyPropertyForm, title: 'Apto centro', address: { ...emptyPropertyForm.address, street: 'Rua A', city: 'Curitiba', state: 'PR' } }

  it('aceita o mínimo obrigatório', () => {
    expect(propertyFormSchema.safeParse(valid).success).toBe(true)
  })

  it('suítes não podem exceder quartos e coordenadas vêm juntas', () => {
    expect(propertyFormSchema.safeParse({ ...valid, bedrooms: '1', suites: '2' }).success).toBe(false)
    expect(propertyFormSchema.safeParse({ ...valid, latitude: '-25,4' }).success).toBe(false)
    expect(propertyFormSchema.safeParse({ ...valid, latitude: '-25,4', longitude: '-49,2' }).success).toBe(true)
  })
})
