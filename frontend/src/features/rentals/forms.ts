import { decimalPlaces, decimalToInput, parseDecimal } from '@/lib/brazil'
import type { ContractParty, ContractPartyBody, PartyRole } from './schemas'

/** Linha editável de parte do contrato (texto digitado; convertido em `partiesToBody`). */
export interface PartyRow {
  key: string
  role: PartyRole
  clientId: number | null
  ownerId: number | null
  name: string
  share: string
  isPrimary: boolean
}

/** Linhas a partir das partes vigentes (sem data de saída). */
export function partyRowsFrom(parties: readonly ContractParty[]): PartyRow[] {
  return parties
    .filter((p) => p.endDate === null)
    .map((p) => ({
      key: `${p.role}-${p.clientId ?? ''}-${p.ownerId ?? ''}`,
      role: p.role,
      clientId: p.clientId,
      ownerId: p.ownerId,
      name: p.name,
      share: decimalToInput(p.sharePercent, 4),
      isPrimary: p.isPrimary,
    }))
}

/** Valida as linhas e monta o corpo da API; devolve a mensagem de erro quando houver. */
export function partiesToBody(rows: readonly PartyRow[]): { parties: ContractPartyBody[] } | { error: string } {
  const landlords = rows.filter((r) => r.role === 'Locador')
  let sum = 0
  for (const l of landlords) {
    const n = parseDecimal(l.share)
    if (n === null || Number.isNaN(n) || n <= 0 || n > 100 || decimalPlaces(n) > 4)
      return { error: `Participação de ${l.name}: informe um percentual maior que 0 e até 100, com até 4 casas.` }
    sum += Math.round(n * 10_000)
  }
  if (landlords.length > 0 && sum !== 1_000_000) return { error: 'A soma das participações dos locadores deve ser exatamente 100%.' }
  return {
    parties: rows.map((r) => ({
      role: r.role,
      clientId: r.role === 'Locador' ? null : r.clientId,
      ownerId: r.role === 'Locador' ? r.ownerId : null,
      sharePercent: r.role === 'Locador' ? parseDecimal(r.share) : null,
      isPrimary: r.isPrimary,
    })),
  }
}

/** Valor monetário digitado (pt-BR): devolve o número, `null` (vazio e opcional) ou a mensagem de erro. */
export function readMoney(value: string, { required = true, allowNegative = false, allowZero = false } = {}): number | string | null {
  const s = value.trim().replace(/\s|R\$/g, '')
  if (!s) return required ? 'Obrigatório.' : null
  const normalized = s.includes(',') ? s.replace(/\./g, '').replace(',', '.') : s
  if (!/^-?\d+(\.\d{1,2})?$/.test(normalized)) return 'Valor inválido (até 2 casas decimais).'
  const n = Number(normalized)
  if (!allowNegative && n < 0) return 'O valor não pode ser negativo.'
  if (!allowZero && n === 0) return 'Informe um valor diferente de zero.'
  return n
}
