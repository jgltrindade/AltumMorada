import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as clientsApi from './api'
import type { ClientListParams, ClientRequestBody } from './schemas'

export const clientKeys = {
  all: ['clients'] as const,
  list: (params: ClientListParams) => ['clients', 'list', params] as const,
  detail: (id: number) => ['clients', 'detail', id] as const,
  duplicates: (probe: object) => ['clients', 'duplicates', probe] as const,
}

export function useClients(params: ClientListParams) {
  return useQuery({ queryKey: clientKeys.list(params), queryFn: ({ signal }) => clientsApi.listClients(params, signal), placeholderData: keepPreviousData })
}

export function useClient(id: number | null) {
  return useQuery({
    queryKey: clientKeys.detail(id ?? 0),
    queryFn: ({ signal }) => clientsApi.getClient(id ?? 0, signal),
    enabled: id !== null,
    staleTime: 0,
    refetchOnWindowFocus: false,
  })
}

/** Possíveis duplicidades (documento/e-mail/telefone); só consulta quando há algo a comparar. */
export function useClientDuplicates(probe: { document: string; emails: string; phones: string; excludeId: number | null }, enabled: boolean) {
  const hasValues = !!(probe.document || probe.emails || probe.phones)
  return useQuery({
    queryKey: clientKeys.duplicates(probe),
    queryFn: ({ signal }) => clientsApi.findDuplicates(probe, signal),
    enabled: enabled && hasValues,
    staleTime: 30_000,
  })
}

function useInvalidateClients() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: clientKeys.all })
}

export function useCreateClient() {
  const invalidate = useInvalidateClients()
  return useMutation({ mutationFn: (body: ClientRequestBody) => clientsApi.createClient(body), onSuccess: invalidate })
}

export function useUpdateClient() {
  const invalidate = useInvalidateClients()
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: ClientRequestBody & { version: number } }) => clientsApi.updateClient(id, body),
    onSuccess: invalidate,
  })
}

export function useDeleteClient() {
  const invalidate = useInvalidateClients()
  return useMutation({ mutationFn: (id: number) => clientsApi.deleteClient(id), onSuccess: invalidate })
}
