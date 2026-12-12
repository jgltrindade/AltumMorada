import { describe, expect, it } from 'vitest'
import { dateTimeParts, greeting } from './format'

describe('greeting', () => {
  // Instantes em UTC; Brasília = UTC−3.
  it('usa a hora de Brasília', () => {
    expect(greeting(Date.parse('2026-12-06T10:00:00Z'))).toBe('Bom dia') // 07h
    expect(greeting(Date.parse('2026-12-06T15:00:00Z'))).toBe('Boa tarde') // 12h
    expect(greeting(Date.parse('2026-12-06T21:00:00Z'))).toBe('Boa noite') // 18h
    expect(greeting(Date.parse('2026-12-06T07:59:00Z'))).toBe('Boa noite') // 04h59
  })
})

describe('dateTimeParts', () => {
  it('converte UTC para Brasília e separa dia, mês e hora', () => {
    expect(dateTimeParts('2026-12-07T13:00:00Z')).toEqual({ day: '07', month: 'dez', time: '10:00' })
    expect(dateTimeParts('2026-12-08T01:30:00')).toEqual({ day: '07', month: 'dez', time: '22:30' })
  })

  it('devolve nulo para data inválida', () => {
    expect(dateTimeParts('não é data')).toBeNull()
  })
})
