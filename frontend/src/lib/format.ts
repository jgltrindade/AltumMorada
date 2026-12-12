/** Datas da API são UTC; exibição sempre em America/Sao_Paulo (docs/architecture.md §6). */
const dateTimeFormatter = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  dateStyle: 'short',
  timeStyle: 'short',
})

function parseUtc(isoUtc: string): Date {
  return new Date(isoUtc.endsWith('Z') || /[+-]\d\d:\d\d$/.test(isoUtc) ? isoUtc : `${isoUtc}Z`)
}

export function formatDateTime(isoUtc: string): string {
  const date = parseUtc(isoUtc)
  return Number.isNaN(date.getTime()) ? '—' : dateTimeFormatter.format(date)
}

const partsFormatter = new Intl.DateTimeFormat('pt-BR', {
  timeZone: 'America/Sao_Paulo',
  day: '2-digit',
  month: 'short',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
})

/** Dia, mês abreviado (sem ponto) e hora de um instante UTC, em Brasília — para selos de agenda. */
export function dateTimeParts(isoUtc: string): { day: string; month: string; time: string } | null {
  const date = parseUtc(isoUtc)
  if (Number.isNaN(date.getTime())) return null
  const parts = Object.fromEntries(partsFormatter.formatToParts(date).map((p) => [p.type, p.value]))
  return { day: parts.day ?? '', month: (parts.month ?? '').replace('.', ''), time: `${parts.hour ?? ''}:${parts.minute ?? ''}` }
}

const hourFormatter = new Intl.DateTimeFormat('pt-BR', { timeZone: 'America/Sao_Paulo', hour: 'numeric', hourCycle: 'h23' })

/** Saudação pela hora de Brasília: bom dia (5–11h), boa tarde (12–17h), boa noite. */
export function greeting(nowMs: number): string {
  const hour = Number(hourFormatter.format(nowMs))
  return hour >= 5 && hour < 12 ? 'Bom dia' : hour >= 12 && hour < 18 ? 'Boa tarde' : 'Boa noite'
}

/** Descrição curta do navegador a partir do User-Agent, apenas para exibição de sessões. */
export function describeUserAgent(userAgent: string | null): string {
  if (!userAgent) return 'Dispositivo desconhecido'
  const browser = /Edg\//.test(userAgent) ? 'Edge' : /Chrome\//.test(userAgent) ? 'Chrome' : /Firefox\//.test(userAgent) ? 'Firefox' : /Safari\//.test(userAgent) ? 'Safari' : 'Navegador'
  const os = /Windows/.test(userAgent) ? 'Windows' : /Android/.test(userAgent) ? 'Android' : /iPhone|iPad/.test(userAgent) ? 'iOS' : /Mac OS X/.test(userAgent) ? 'macOS' : /Linux/.test(userAgent) ? 'Linux' : ''
  return os ? `${browser} · ${os}` : browser
}

/** Iniciais (até 2 letras) para avatares. */
export function initials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean)
  const first = parts[0]?.[0] ?? ''
  const last = parts.length > 1 ? (parts[parts.length - 1]?.[0] ?? '') : ''
  return (first + last).toUpperCase() || '?'
}

const currencyFormatter = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const numberFormatter = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 })

export function formatCurrency(value: number | null | undefined): string {
  return value === null || value === undefined ? '—' : currencyFormatter.format(value)
}

export function formatNumber(value: number | null | undefined, maxDecimals = 2): string {
  if (value === null || value === undefined) return '—'
  return maxDecimals === 2 ? numberFormatter.format(value) : value.toLocaleString('pt-BR', { maximumFractionDigits: maxDecimals })
}

export function formatPercent(value: number | null | undefined): string {
  return value === null || value === undefined ? 'a definir' : `${value.toLocaleString('pt-BR', { maximumFractionDigits: 4 })}%`
}

/** Datas civis (DateOnly, "aaaa-mm-dd") exibidas sem conversão de fuso. */
export function formatDate(isoDate: string | null | undefined): string {
  if (!isoDate) return '—'
  const [y, m, d] = isoDate.slice(0, 10).split('-')
  return y && m && d ? `${d}/${m}/${y}` : '—'
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(0)} KB`
  return `${(bytes / 1024 / 1024).toLocaleString('pt-BR', { maximumFractionDigits: 1 })} MB`
}
