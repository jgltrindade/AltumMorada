import { ApiError } from '@/services/http'

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message
  return 'Ocorreu um erro inesperado.'
}
