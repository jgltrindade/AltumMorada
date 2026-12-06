import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as ownersApi from './api'
import type { OwnerListParams, OwnerRequestBody } from './schemas'

export const ownerKeys = {
  all: ['owners'] as const,
  list: (params: OwnerListParams) => ['owners', 'list', params] as const,
  detail: (id: number) => ['owners', 'detail', id] as const,
}

export function useOwners(params: OwnerListParams, enabled = true) {
  return useQuery({
    queryKey: ownerKeys.list(params),
    queryFn: ({ signal }) => ownersApi.listOwners(params, signal),
    placeholderData: keepPreviousData,
    enabled,
  })
}

export function useOwner(id: number | null) {
  return useQuery({
    queryKey: ownerKeys.detail(id ?? 0),
    queryFn: ({ signal }) => ownersApi.getOwner(id ?? 0, signal),
    enabled: id !== null,
    staleTime: 0,
    refetchOnWindowFocus: false,
  })
}

function useInvalidateOwners() {
  const queryClient = useQueryClient()
  // Imóveis exibem nomes de proprietários: também ficam desatualizados.
  return () => Promise.all([queryClient.invalidateQueries({ queryKey: ownerKeys.all }), queryClient.invalidateQueries({ queryKey: ['properties'] })])
}

export function useCreateOwner() {
  const invalidate = useInvalidateOwners()
  return useMutation({ mutationFn: (body: OwnerRequestBody) => ownersApi.createOwner(body), onSuccess: invalidate })
}

export function useUpdateOwner() {
  const invalidate = useInvalidateOwners()
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: OwnerRequestBody & { version: number } }) => ownersApi.updateOwner(id, body),
    onSuccess: invalidate,
  })
}

export function useDeleteOwner() {
  const invalidate = useInvalidateOwners()
  return useMutation({ mutationFn: (id: number) => ownersApi.deleteOwner(id), onSuccess: invalidate })
}
