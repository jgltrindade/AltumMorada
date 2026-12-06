import { z } from 'zod'

export const BRAZIL_STATES = [
  'AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA', 'MT', 'MS', 'MG', 'PA',
  'PB', 'PR', 'PE', 'PI', 'RJ', 'RN', 'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO',
] as const

export const onlyDigits = (value: string) => value.replace(/\D/g, '')

/** Espelha Domain/Common/BrazilianDocument.cs (o backend continua sendo a fonte da verdade). */
export function isValidCpf(value: string): boolean {
  const d = onlyDigits(value)
  if (d.length !== 11 || /^(\d)\1+$/.test(d)) return false
  const check = (len: number) => {
    let sum = 0
    for (let i = 0; i < len; i++) sum += Number(d[i]) * (len + 1 - i)
    const r = sum % 11
    return r < 2 ? 0 : 11 - r
  }
  return check(9) === Number(d[9]) && check(10) === Number(d[10])
}

export function isValidCnpj(value: string): boolean {
  const d = onlyDigits(value)
  if (d.length !== 14 || /^(\d)\1+$/.test(d)) return false
  const check = (len: number) => {
    const weights = len === 12 ? [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2] : [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]
    const sum = weights.reduce((acc, w, i) => acc + Number(d[i]) * w, 0)
    const r = sum % 11
    return r < 2 ? 0 : 11 - r
  }
  return check(12) === Number(d[12]) && check(13) === Number(d[13])
}

export type PersonType = 'Fisica' | 'Juridica'
export const personTypeSchema = z.enum(['Fisica', 'Juridica'])
export const PERSON_TYPE_LABEL: Record<PersonType, string> = { Fisica: 'Pessoa física', Juridica: 'Pessoa jurídica' }

export function isValidDocument(type: PersonType, value: string) {
  return type === 'Fisica' ? isValidCpf(value) : isValidCnpj(value)
}

/** Formata CPF/CNPJ completo; valores mascarados pelo servidor (com *) são exibidos como vieram. */
export function formatDocument(value: string | null | undefined): string {
  if (!value) return '—'
  if (value.includes('*')) return value
  const d = onlyDigits(value)
  if (d.length === 11) return d.replace(/(\d{3})(\d{3})(\d{3})(\d{2})/, '$1.$2.$3-$4')
  if (d.length === 14) return d.replace(/(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})/, '$1.$2.$3/$4-$5')
  return value
}

export function formatCep(value: string | null | undefined): string {
  const d = onlyDigits(value ?? '')
  return d.length === 8 ? `${d.slice(0, 5)}-${d.slice(5)}` : (value ?? '')
}

/**
 * Converte número digitado em pt-BR ("1.234,56", "1234,5", "1234.5") para number.
 * Retorna null para vazio e NaN para texto inválido.
 */
export function parseDecimal(value: string): number | null {
  const s = value.trim().replace(/\s|R\$|%/g, '')
  if (!s) return null
  const normalized = s.includes(',') ? s.replace(/\./g, '').replace(',', '.') : s
  return /^-?\d+(\.\d+)?$/.test(normalized) ? Number(normalized) : Number.NaN
}

/** Casas decimais de um número digitado (após parseDecimal). */
export function decimalPlaces(n: number): number {
  const [, frac = ''] = String(n).split('.')
  return frac.length
}

/** Número em texto pt-BR para preencher formulários. */
export function decimalToInput(n: number | null | undefined, maxDecimals = 2): string {
  if (n === null || n === undefined) return ''
  return n.toLocaleString('pt-BR', { maximumFractionDigits: maxDecimals, useGrouping: false })
}

/** Campo decimal opcional digitado como texto. */
export function optionalDecimal({ min = 0, max = Number.MAX_SAFE_INTEGER, decimals = 2, label = 'Valor' } = {}) {
  return z.string().superRefine((v, ctx) => {
    const n = parseDecimal(v)
    if (n === null) return
    if (Number.isNaN(n)) ctx.addIssue({ code: 'custom', message: `${label} inválido.` })
    else if (n < min || n > max) ctx.addIssue({ code: 'custom', message: `${label} deve estar entre ${min} e ${max.toLocaleString('pt-BR')}.` })
    else if (decimalPlaces(n) > decimals) ctx.addIssue({ code: 'custom', message: `Use no máximo ${decimals} casas decimais.` })
  })
}

/** Campo inteiro opcional digitado como texto. */
export function optionalInt({ min = 0, max = 999, label = 'Valor' } = {}) {
  return z.string().superRefine((v, ctx) => {
    if (!v.trim()) return
    const n = Number(v)
    if (!Number.isInteger(n) || n < min || n > max) ctx.addIssue({ code: 'custom', message: `${label}: inteiro entre ${min} e ${max}.` })
  })
}

export const toOptionalNumber = (v: string) => {
  const n = parseDecimal(v)
  return n === null || Number.isNaN(n) ? null : n
}
export const toOptionalInt = (v: string) => (v.trim() ? Number(v) : null)
export const toOptionalText = (s: string) => (s.trim() ? s.trim() : null)
