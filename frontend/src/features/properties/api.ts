import { z } from 'zod'
import type { BrokerRole, OfferStatus, PropertyStatus } from '@/features/shared/real-estate'
import { pagedResultSchema, toQueryString, type PagedResult } from '@/lib/paging'
import { apiRequest } from '@/services/http'
import {
  brokerItemSchema,
  featureRefSchema,
  propertyDetailSchema,
  propertyImageSchema,
  propertyListItemSchema,
  propertyOfferSchema,
  type BrokerItem,
  type FeatureRef,
  type OfferRequestBody,
  type PropertyDetail,
  type PropertyImage,
  type PropertyListItem,
  type PropertyListParams,
  type PropertyOffer,
  type PropertyRequestBody,
} from './schemas'

const propertyPageSchema = pagedResultSchema(propertyListItemSchema)

export async function listProperties(params: PropertyListParams, signal?: AbortSignal): Promise<PagedResult<PropertyListItem>> {
  const qs = toQueryString({
    search: params.search.trim(),
    status: params.status,
    type: params.type,
    purpose: params.purpose,
    page: params.page,
    pageSize: params.pageSize,
  })
  return propertyPageSchema.parse(await apiRequest<unknown>(`/api/properties${qs}`, { signal }))
}

export async function getProperty(id: number, signal?: AbortSignal): Promise<PropertyDetail> {
  return propertyDetailSchema.parse(await apiRequest<unknown>(`/api/properties/${id}`, { signal }))
}

export async function createProperty(body: PropertyRequestBody): Promise<PropertyDetail> {
  return propertyDetailSchema.parse(await apiRequest<unknown>('/api/properties', { method: 'POST', body }))
}

export async function updateProperty(id: number, body: PropertyRequestBody & { version: number }): Promise<PropertyDetail> {
  return propertyDetailSchema.parse(await apiRequest<unknown>(`/api/properties/${id}`, { method: 'PUT', body }))
}

export async function changePropertyStatus(id: number, status: PropertyStatus, version: number): Promise<PropertyDetail> {
  return propertyDetailSchema.parse(await apiRequest<unknown>(`/api/properties/${id}/status`, { method: 'POST', body: { status, version } }))
}

export async function setPropertyOwners(
  id: number,
  owners: { ownerId: number; sharePercent: number | null }[],
  version: number,
): Promise<PropertyDetail> {
  return propertyDetailSchema.parse(await apiRequest<unknown>(`/api/properties/${id}/owners`, { method: 'PUT', body: { owners, version } }))
}

export async function setPropertyBrokers(id: number, brokers: { brokerId: number; role: BrokerRole }[], version: number): Promise<PropertyDetail> {
  return propertyDetailSchema.parse(await apiRequest<unknown>(`/api/properties/${id}/brokers`, { method: 'PUT', body: { brokers, version } }))
}

export async function createOffer(propertyId: number, body: OfferRequestBody): Promise<PropertyOffer> {
  return propertyOfferSchema.parse(await apiRequest<unknown>(`/api/properties/${propertyId}/offers`, { method: 'POST', body }))
}

export async function updateOffer(propertyId: number, offerId: number, body: OfferRequestBody & { version: number }): Promise<PropertyOffer> {
  return propertyOfferSchema.parse(await apiRequest<unknown>(`/api/properties/${propertyId}/offers/${offerId}`, { method: 'PUT', body }))
}

export async function changeOfferStatus(propertyId: number, offerId: number, status: OfferStatus, version: number): Promise<PropertyOffer> {
  return propertyOfferSchema.parse(
    await apiRequest<unknown>(`/api/properties/${propertyId}/offers/${offerId}/status`, { method: 'POST', body: { status, version } }),
  )
}

export async function uploadImage(propertyId: number, file: File): Promise<PropertyImage> {
  const form = new FormData()
  form.append('file', file)
  return propertyImageSchema.parse(await apiRequest<unknown>(`/api/properties/${propertyId}/images`, { method: 'POST', body: form }))
}

export async function deleteImage(propertyId: number, imageId: number): Promise<void> {
  await apiRequest<unknown>(`/api/properties/${propertyId}/images/${imageId}`, { method: 'DELETE' })
}

export async function setMainImage(propertyId: number, imageId: number): Promise<PropertyImage[]> {
  return z.array(propertyImageSchema).parse(await apiRequest<unknown>(`/api/properties/${propertyId}/images/${imageId}/main`, { method: 'POST' }))
}

export async function reorderImages(propertyId: number, imageIds: number[]): Promise<PropertyImage[]> {
  return z.array(propertyImageSchema).parse(await apiRequest<unknown>(`/api/properties/${propertyId}/images/order`, { method: 'PUT', body: { imageIds } }))
}

export async function updateImageCaption(propertyId: number, imageId: number, caption: string | null): Promise<PropertyImage> {
  return propertyImageSchema.parse(
    await apiRequest<unknown>(`/api/properties/${propertyId}/images/${imageId}/caption`, { method: 'PUT', body: { caption } }),
  )
}

export async function listFeatures(signal?: AbortSignal): Promise<FeatureRef[]> {
  return z.array(featureRefSchema).parse(await apiRequest<unknown>('/api/features', { signal }))
}

export async function listBrokers(signal?: AbortSignal): Promise<BrokerItem[]> {
  return z.array(brokerItemSchema).parse(await apiRequest<unknown>('/api/brokers', { signal }))
}
