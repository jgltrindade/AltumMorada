import { Outlet } from 'react-router'
import { ForbiddenState } from '@/components/feedback/States'
import { hasPermission, useSession } from '@/features/auth/hooks'

/** Esconde páginas sem a permissão necessária (experiência de uso; o backend devolve 403 de qualquer forma). */
export function RequirePermission({ permission }: { permission: string }) {
  const { data: user } = useSession()
  return hasPermission(user, permission) ? <Outlet /> : <ForbiddenState />
}
