import { describe, expect, it } from 'vitest'
import { decimalToInput, formatDocument, isValidCnpj, isValidCpf, isValidDocument, parseDecimal } from './brazil'

describe('documentos', () => {
  it('valida CPF pelos dígitos verificadores', () => {
    expect(isValidCpf('529.982.247-25')).toBe(true)
    expect(isValidCpf('52998224725')).toBe(true)
    expect(isValidCpf('529.982.247-24')).toBe(false)
    expect(isValidCpf('111.111.111-11')).toBe(false)
    expect(isValidCpf('123')).toBe(false)
  })

  it('valida CNPJ pelos dígitos verificadores', () => {
    expect(isValidCnpj('11.222.333/0001-81')).toBe(true)
    expect(isValidCnpj('11.222.333/0001-80')).toBe(false)
    expect(isValidCnpj('00.000.000/0000-00')).toBe(false)
  })

  it('escolhe a validação pelo tipo de pessoa', () => {
    expect(isValidDocument('Fisica', '529.982.247-25')).toBe(true)
    expect(isValidDocument('Juridica', '529.982.247-25')).toBe(false)
    expect(isValidDocument('Juridica', '11222333000181')).toBe(true)
  })

  it('formata documentos completos e preserva mascarados', () => {
    expect(formatDocument('52998224725')).toBe('529.982.247-25')
    expect(formatDocument('11222333000181')).toBe('11.222.333/0001-81')
    expect(formatDocument('***.982.247-**')).toBe('***.982.247-**')
    expect(formatDocument(null)).toBe('—')
  })
})

describe('parseDecimal', () => {
  it('aceita formato brasileiro e com ponto decimal', () => {
    expect(parseDecimal('1.234,56')).toBe(1234.56)
    expect(parseDecimal('R$ 2.500,00')).toBe(2500)
    expect(parseDecimal('33,3333%')).toBe(33.3333)
    expect(parseDecimal('1500.5')).toBe(1500.5)
  })

  it('distingue vazio de inválido', () => {
    expect(parseDecimal('')).toBeNull()
    expect(parseDecimal('   ')).toBeNull()
    expect(parseDecimal('abc')).toBeNaN()
    expect(parseDecimal('1,2,3')).toBeNaN()
  })

  it('converte número para o campo com vírgula', () => {
    expect(decimalToInput(1234.5)).toBe('1234,5')
    expect(decimalToInput(null)).toBe('')
  })
})
