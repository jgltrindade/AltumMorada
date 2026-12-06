import { Outlet } from 'react-router'
import { ForbiddenState } from '@/components/feedback/States'
import { hasPermission, useSession } from '@/features/auth/hooks'

/**
 * Esconde páginas sem a permissão necessária (experiência de uso; o backend devolve 403 de qualquer forma).
 * Com uma lista, basta qualquer uma delas (ex.: relatórios financeiros ou comerciais).
 */
export function RequirePermission({ permission }: { permission: string | readonly string[] }) {
  const { data: user } = useSession()
  const required = typeof permission === 'string' ? [permission] : permission
  return required.some((p) => hasPermission(user, p)) ? <Outlet /> : <ForbiddenState />
}
