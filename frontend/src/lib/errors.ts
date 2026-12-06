import { ApiError } from '@/services/http'

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message
  return 'Ocorreu um erro inesperado.'
}

/** Mensagens por campo de um erro de validação da API (400), já em camelCase como nos DTOs. */
export function fieldErrorsOf(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError)) return {}
  const out: Record<string, string> = {}
  for (const [key, messages] of Object.entries(error.fieldErrors)) {
    const first = messages[0]
    if (first) out[key.charAt(0).toLowerCase() + key.slice(1)] = first
  }
  return out
}

/** Mensagem completa: título do erro seguido das mensagens por campo, para alertas de formulário. */
export function detailedErrorMessage(error: unknown): string {
  const fields = Object.values(fieldErrorsOf(error))
  return fields.length ? `${errorMessage(error)} ${fields.join(' ')}` : errorMessage(error)
}
