import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import type { BrokerRole, OfferStatus, PropertyStatus } from '@/features/shared/real-estate'
import * as api from './api'
import type { OfferRequestBody, PropertyListParams, PropertyRequestBody } from './schemas'

export const propertyKeys = {
  all: ['properties'] as const,
  list: (params: PropertyListParams) => ['properties', 'list', params] as const,
  detail: (id: number) => ['properties', 'detail', id] as const,
  features: ['lookups', 'features'] as const,
  brokers: ['lookups', 'brokers'] as const,
}

export function useProperties(params: PropertyListParams) {
  return useQuery({ queryKey: propertyKeys.list(params), queryFn: ({ signal }) => api.listProperties(params, signal), placeholderData: keepPreviousData })
}

export function useProperty(id: number | null) {
  return useQuery({
    queryKey: propertyKeys.detail(id ?? 0),
    queryFn: ({ signal }) => api.getProperty(id ?? 0, signal),
    enabled: id !== null,
    staleTime: 0,
    refetchOnWindowFocus: false,
  })
}

export function useFeatures() {
  return useQuery({ queryKey: propertyKeys.features, queryFn: ({ signal }) => api.listFeatures(signal), staleTime: 10 * 60_000 })
}

export function useBrokers(enabled = true) {
  return useQuery({ queryKey: propertyKeys.brokers, queryFn: ({ signal }) => api.listBrokers(signal), staleTime: 5 * 60_000, enabled })
}

/** Toda alteração de um imóvel invalida listas e o detalhe (versão, composição, preços e imagem principal mudam juntos). */
function useInvalidateProperties() {
  const queryClient = useQueryClient()
  return () => Promise.all([queryClient.invalidateQueries({ queryKey: propertyKeys.all }), queryClient.invalidateQueries({ queryKey: ['owners'] })])
}

export function useCreateProperty() {
  const invalidate = useInvalidateProperties()
  return useMutation({ mutationFn: (body: PropertyRequestBody) => api.createProperty(body), onSuccess: invalidate })
}

export function useUpdateProperty() {
  const invalidate = useInvalidateProperties()
  return useMutation({
    mutationFn: ({ id, body }: { id: number; body: PropertyRequestBody & { version: number } }) => api.updateProperty(id, body),
    onSuccess: invalidate,
  })
}

export function useChangePropertyStatus() {
  const invalidate = useInvalidateProperties()
  return useMutation({
    mutationFn: ({ id, status, version }: { id: number; status: PropertyStatus; version: number }) => api.changePropertyStatus(id, status, version),
    onSuccess: invalidate,
  })
}

export function useSetPropertyOwners() {
  const invalidate = useInvalidateProperties()
  return useMutation({
    mutationFn: ({ id, owners, version }: { id: number; owners: { ownerId: number; sharePercent: number | null }[]; version: number }) =>
      api.setPropertyOwners(id, owners, version),
    onSuccess: invalidate,
  })
}

export function useSetPropertyBrokers() {
  const invalidate = useInvalidateProperties()
  return useMutation({
    mutationFn: ({ id, brokers, version }: { id: number; brokers: { brokerId: number; role: BrokerRole }[]; version: number }) =>
      api.setPropertyBrokers(id, brokers, version),
    onSuccess: invalidate,
  })
}

export function useSaveOffer(propertyId: number) {
  const invalidate = useInvalidateProperties()
  return useMutation({
    mutationFn: ({ offerId, body, version }: { offerId: number | null; body: OfferRequestBody; version?: number }) =>
      offerId === null ? api.createOffer(propertyId, body) : api.updateOffer(propertyId, offerId, { ...body, version: version ?? 0 }),
    onSuccess: invalidate,
  })
}

export function useChangeOfferStatus(propertyId: number) {
  const invalidate = useInvalidateProperties()
  return useMutation({
    mutationFn: ({ offerId, status, version }: { offerId: number; status: OfferStatus; version: number }) =>
      api.changeOfferStatus(propertyId, offerId, status, version),
    onSuccess: invalidate,
  })
}

export function useUploadImage(propertyId: number) {
  return useMutation({ mutationFn: (file: File) => api.uploadImage(propertyId, file) })
}

export function useImageActions(propertyId: number) {
  const invalidate = useInvalidateProperties()
  const remove = useMutation({ mutationFn: (imageId: number) => api.deleteImage(propertyId, imageId), onSuccess: invalidate })
  const setMain = useMutation({ mutationFn: (imageId: number) => api.setMainImage(propertyId, imageId), onSuccess: invalidate })
  const reorder = useMutation({ mutationFn: (imageIds: number[]) => api.reorderImages(propertyId, imageIds), onSuccess: invalidate })
  const caption = useMutation({
    mutationFn: ({ imageId, caption }: { imageId: number; caption: string | null }) => api.updateImageCaption(propertyId, imageId, caption),
    onSuccess: invalidate,
  })
  return { remove, setMain, reorder, caption, invalidate }
}
