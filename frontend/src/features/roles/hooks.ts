import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { authKeys } from '@/features/auth/hooks'
import * as rolesApi from './api'

export const roleKeys = {
  all: ['roles'] as const,
  list: ['roles', 'list'] as const,
  permissions: ['roles', 'permissions'] as const,
}

export function useRoles() {
  return useQuery({ queryKey: roleKeys.list, queryFn: ({ signal }) => rolesApi.listRoles(signal), staleTime: 60_000 })
}

export function usePermissionCatalog() {
  return useQuery({ queryKey: roleKeys.permissions, queryFn: ({ signal }) => rolesApi.listPermissions(signal), staleTime: 5 * 60_000 })
}

export function useUpdateRolePermissions() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, permissions }: { id: number; permissions: string[] }) => rolesApi.updateRolePermissions(id, permissions),
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: roleKeys.all }),
        queryClient.invalidateQueries({ queryKey: authKeys.me }),
      ]),
  })
}
