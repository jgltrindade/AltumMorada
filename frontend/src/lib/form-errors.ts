import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'
import { ApiError } from '@/services/http'

/**
 * Aplica erros de validação do backend (ValidationProblemDetails, chaves em camelCase) nos campos do formulário.
 * Retorna a mensagem geral a exibir quando o erro não pertence a um campo conhecido.
 */
export function applyApiErrors<T extends FieldValues>(error: unknown, fields: readonly Path<T>[], setError: UseFormSetError<T>): string | null {
  if (!(error instanceof ApiError)) return 'Não foi possível concluir a operação.'
  let unmatched = Object.keys(error.fieldErrors).length === 0
  for (const [key, messages] of Object.entries(error.fieldErrors)) {
    const field = fields.find((f) => f === key)
    if (field && messages[0]) setError(field, { type: 'server', message: messages[0] })
    else unmatched = true
  }
  return unmatched ? error.message : null
}
