import { z } from 'zod'
import { addressDtoSchema, addressFormSchema, addressToForm, addressToRequest, emptyAddress, type AddressDto } from '@/features/shared/address'
import {
  brokerRoleSchema,
  compositionSchema,
  featureCategorySchema,
  offerPurposeSchema,
  offerStatusSchema,
  propertyStatusSchema,
  propertyTypeSchema,
  type BrokerRole,
  type OfferPurpose,
  type OfferStatus,
  type PropertyStatus,
  type PropertyType,
} from '@/features/shared/real-estate'
import { decimalToInput, optionalDecimal, optionalInt, parseDecimal, toOptionalInt, toOptionalNumber, toOptionalText } from '@/lib/brazil'

/** Espelha Application/Properties/PropertyDtos.cs. */
export const propertyListItemSchema = z.object({
  id: z.number(),
  code: z.string(),
  title: z.string(),
  type: propertyTypeSchema,
  status: propertyStatusSchema,
  district: z.string().nullable(),
  city: z.string().nullable(),
  state: z.string().nullable(),
  bedrooms: z.number(),
  parkingSpaces: z.number(),
  privateArea: z.number().nullable(),
  mainImageId: z.number().nullable(),
  salePrice: z.number().nullable(),
  rentPrice: z.number().nullable(),
  composition: compositionSchema,
  createdAt: z.string(),
})
export type PropertyListItem = z.infer<typeof propertyListItemSchema>

export const featureRefSchema = z.object({ id: z.number(), name: z.string(), category: featureCategorySchema })
export type FeatureRef = z.infer<typeof featureRefSchema>

export const propertyBrokerSchema = z.object({
  id: z.number(),
  brokerId: z.number(),
  brokerName: z.string(),
  role: brokerRoleSchema,
  startDate: z.string(),
  endDate: z.string().nullable(),
})
export type PropertyBroker = z.infer<typeof propertyBrokerSchema>

export const propertyOwnerSchema = z.object({
  id: z.number(),
  ownerId: z.number(),
  ownerName: z.string(),
  documentMasked: z.string(),
  sharePercent: z.number().nullable(),
  startDate: z.string(),
  endDate: z.string().nullable(),
})
export type PropertyOwner = z.infer<typeof propertyOwnerSchema>

export const propertyImageSchema = z.object({
  id: z.number(),
  originalFileName: z.string(),
  contentType: z.string(),
  sizeBytes: z.number(),
  width: z.number(),
  height: z.number(),
  sortOrder: z.number(),
  isMain: z.boolean(),
  caption: z.string().nullable(),
  createdAt: z.string(),
})
export type PropertyImage = z.infer<typeof propertyImageSchema>

export const propertyOfferSchema = z.object({
  id: z.number(),
  purpose: offerPurposeSchema,
  price: z.number(),
  status: offerStatusSchema,
  conditions: z.string().nullable(),
  acceptsFinancing: z.boolean().nullable(),
  acceptsExchange: z.boolean().nullable(),
  publishedAt: z.string().nullable(),
  startDate: z.string(),
  endDate: z.string().nullable(),
  responsibleBrokerId: z.number().nullable(),
  responsibleBrokerName: z.string().nullable(),
  createdAt: z.string(),
  version: z.number(),
})
export type PropertyOffer = z.infer<typeof propertyOfferSchema>

export const propertyDetailSchema = z.object({
  id: z.number(),
  code: z.string(),
  title: z.string(),
  description: z.string().nullable(),
  type: propertyTypeSchema,
  status: propertyStatusSchema,
  address: addressDtoSchema,
  latitude: z.number().nullable(),
  longitude: z.number().nullable(),
  totalArea: z.number().nullable(),
  privateArea: z.number().nullable(),
  bedrooms: z.number(),
  suites: z.number(),
  bathrooms: z.number(),
  parkingSpaces: z.number(),
  floor: z.number().nullable(),
  isFurnished: z.boolean(),
  acceptsPets: z.boolean(),
  condoFeeReference: z.number().nullable(),
  iptuAnnualReference: z.number().nullable(),
  notes: z.string().nullable(),
  features: z.array(featureRefSchema),
  brokers: z.array(propertyBrokerSchema),
  owners: z.array(propertyOwnerSchema),
  composition: compositionSchema,
  images: z.array(propertyImageSchema),
  offers: z.array(propertyOfferSchema),
  createdAt: z.string(),
  updatedAt: z.string().nullable(),
  version: z.number(),
})
export type PropertyDetail = z.infer<typeof propertyDetailSchema>

export const brokerItemSchema = z.object({ id: z.number(), name: z.string(), creci: z.string().nullable(), creciState: z.string().nullable() })
export type BrokerItem = z.infer<typeof brokerItemSchema>

export const imageUrl = (propertyId: number, imageId: number) => `/api/properties/${propertyId}/images/${imageId}/content`

// ---------------- Formulário do imóvel ----------------

const text = (max: number) => z.string().trim().max(max, `Máximo de ${max} caracteres.`)
const count = (label: string) => z.string().trim().refine((v) => /^\d{1,2}$/.test(v), `${label}: inteiro entre 0 e 99.`)

/** Espelha PropertyRequestValidator.cs e as regras de Property.Update. */
export const propertyFormSchema = z
  .object({
    title: z.string().trim().min(1, 'Informe o título.').max(150, 'Máximo de 150 caracteres.'),
    description: text(5000),
    type: propertyTypeSchema,
    address: addressFormSchema,
    latitude: optionalDecimal({ min: -90, max: 90, decimals: 6, label: 'Latitude' }),
    longitude: optionalDecimal({ min: -180, max: 180, decimals: 6, label: 'Longitude' }),
    totalArea: optionalDecimal({ max: 99_999_999.99, label: 'Área total' }),
    privateArea: optionalDecimal({ max: 99_999_999.99, label: 'Área privativa' }),
    bedrooms: count('Quartos'),
    suites: count('Suítes'),
    bathrooms: count('Banheiros'),
    parkingSpaces: count('Vagas'),
    floor: optionalInt({ min: -10, max: 300, label: 'Andar' }),
    isFurnished: z.boolean(),
    acceptsPets: z.boolean(),
    condoFeeReference: optionalDecimal({ label: 'Condomínio' }),
    iptuAnnualReference: optionalDecimal({ label: 'IPTU' }),
    notes: text(2000),
    featureIds: z.array(z.number()),
  })
  .superRefine((v, ctx) => {
    if (!v.address.street.trim()) ctx.addIssue({ code: 'custom', path: ['address', 'street'], message: 'Informe o logradouro.' })
    if (!v.address.city.trim()) ctx.addIssue({ code: 'custom', path: ['address', 'city'], message: 'Informe a cidade.' })
    if (!v.address.state) ctx.addIssue({ code: 'custom', path: ['address', 'state'], message: 'Informe a UF.' })
    if (Number(v.suites) > Number(v.bedrooms)) ctx.addIssue({ code: 'custom', path: ['suites'], message: 'Suítes não podem exceder os quartos.' })
    const hasLat = v.latitude.trim() !== ''
    const hasLng = v.longitude.trim() !== ''
    if (hasLat !== hasLng) ctx.addIssue({ code: 'custom', path: [hasLat ? 'longitude' : 'latitude'], message: 'Informe latitude e longitude juntas.' })
  })
export type PropertyFormValues = z.input<typeof propertyFormSchema>

export const emptyPropertyForm: PropertyFormValues = {
  title: '', description: '', type: 'Apartamento', address: emptyAddress, latitude: '', longitude: '', totalArea: '', privateArea: '',
  bedrooms: '0', suites: '0', bathrooms: '0', parkingSpaces: '0', floor: '', isFurnished: false, acceptsPets: false,
  condoFeeReference: '', iptuAnnualReference: '', notes: '', featureIds: [],
}

export function propertyToForm(p: PropertyDetail): PropertyFormValues {
  return {
    title: p.title,
    description: p.description ?? '',
    type: p.type,
    address: addressToForm(p.address),
    latitude: decimalToInput(p.latitude, 6),
    longitude: decimalToInput(p.longitude, 6),
    totalArea: decimalToInput(p.totalArea),
    privateArea: decimalToInput(p.privateArea),
    bedrooms: String(p.bedrooms),
    suites: String(p.suites),
    bathrooms: String(p.bathrooms),
    parkingSpaces: String(p.parkingSpaces),
    floor: p.floor?.toString() ?? '',
    isFurnished: p.isFurnished,
    acceptsPets: p.acceptsPets,
    condoFeeReference: decimalToInput(p.condoFeeReference),
    iptuAnnualReference: decimalToInput(p.iptuAnnualReference),
    notes: p.notes ?? '',
    featureIds: p.features.map((f) => f.id),
  }
}

export interface PropertyRequestBody {
  title: string
  description: string | null
  type: PropertyType
  address: AddressDto
  latitude: number | null
  longitude: number | null
  totalArea: number | null
  privateArea: number | null
  bedrooms: number
  suites: number
  bathrooms: number
  parkingSpaces: number
  floor: number | null
  isFurnished: boolean
  acceptsPets: boolean
  condoFeeReference: number | null
  iptuAnnualReference: number | null
  notes: string | null
  featureIds: number[]
}

export function propertyFormToRequest(v: PropertyFormValues): PropertyRequestBody {
  return {
    title: v.title.trim(),
    description: toOptionalText(v.description),
    type: v.type,
    address: addressToRequest(v.address),
    latitude: toOptionalNumber(v.latitude),
    longitude: toOptionalNumber(v.longitude),
    totalArea: toOptionalNumber(v.totalArea),
    privateArea: toOptionalNumber(v.privateArea),
    bedrooms: Number(v.bedrooms),
    suites: Number(v.suites),
    bathrooms: Number(v.bathrooms),
    parkingSpaces: Number(v.parkingSpaces),
    floor: toOptionalInt(v.floor),
    isFurnished: v.isFurnished,
    acceptsPets: v.acceptsPets,
    condoFeeReference: toOptionalNumber(v.condoFeeReference),
    iptuAnnualReference: toOptionalNumber(v.iptuAnnualReference),
    notes: toOptionalText(v.notes),
    featureIds: v.featureIds,
  }
}

// ---------------- Oferta ----------------

const triState = z.enum(['', 'sim', 'nao'])
export const offerFormSchema = z.object({
  purpose: offerPurposeSchema,
  price: z.string().superRefine((v, ctx) => {
    const n = parseDecimal(v)
    if (n === null) ctx.addIssue({ code: 'custom', message: 'Informe o preço.' })
    else if (Number.isNaN(n) || n <= 0) ctx.addIssue({ code: 'custom', message: 'O preço deve ser maior que zero.' })
    else if (Math.round(n * 100) / 100 !== n) ctx.addIssue({ code: 'custom', message: 'Use no máximo 2 casas decimais.' })
  }),
  conditions: text(2000),
  acceptsFinancing: triState,
  acceptsExchange: triState,
  startDate: z.string(),
  endDate: z.string(),
  responsibleBrokerId: z.string(),
}).superRefine((v, ctx) => {
  if (v.startDate && v.endDate && v.endDate < v.startDate) ctx.addIssue({ code: 'custom', path: ['endDate'], message: 'A data final não pode ser anterior à inicial.' })
})
export type OfferFormValues = z.input<typeof offerFormSchema>

const fromTri = (v: '' | 'sim' | 'nao') => (v === '' ? null : v === 'sim')
const toTri = (v: boolean | null) => (v === null ? '' : v ? 'sim' : 'nao') as '' | 'sim' | 'nao'

export function emptyOfferForm(purpose: OfferPurpose, brokerId: number | null): OfferFormValues {
  return { purpose, price: '', conditions: '', acceptsFinancing: '', acceptsExchange: '', startDate: '', endDate: '', responsibleBrokerId: brokerId ? String(brokerId) : '' }
}

export function offerToForm(o: PropertyOffer): OfferFormValues {
  return {
    purpose: o.purpose,
    price: decimalToInput(o.price),
    conditions: o.conditions ?? '',
    acceptsFinancing: toTri(o.acceptsFinancing),
    acceptsExchange: toTri(o.acceptsExchange),
    startDate: o.startDate,
    endDate: o.endDate ?? '',
    responsibleBrokerId: o.responsibleBrokerId ? String(o.responsibleBrokerId) : '',
  }
}

export interface OfferRequestBody {
  purpose: OfferPurpose
  price: number
  conditions: string | null
  acceptsFinancing: boolean | null
  acceptsExchange: boolean | null
  startDate: string | null
  endDate: string | null
  responsibleBrokerId: number | null
}

export function offerFormToRequest(v: OfferFormValues): OfferRequestBody {
  return {
    purpose: v.purpose,
    price: parseDecimal(v.price) ?? 0,
    conditions: toOptionalText(v.conditions),
    acceptsFinancing: fromTri(v.acceptsFinancing),
    acceptsExchange: fromTri(v.acceptsExchange),
    startDate: v.startDate || null,
    endDate: v.endDate || null,
    responsibleBrokerId: v.responsibleBrokerId ? Number(v.responsibleBrokerId) : null,
  }
}

// ---------------- Composição de proprietários ----------------

export interface OwnerShareRow {
  ownerId: number
  ownerName: string
  documentMasked: string
  /** Percentual digitado (pt-BR); vazio = participação a definir. */
  share: string
}

/** Soma das participações informadas e se a composição será completa (todas informadas e soma = 100). */
export function summarizeShares(rows: OwnerShareRow[]) {
  const values = rows.map((r) => parseDecimal(r.share))
  const invalid = values.some((v) => v !== null && (Number.isNaN(v) || v <= 0 || v > 100 || Math.round(v * 10_000) / 10_000 !== v))
  const informed = values.filter((v): v is number => v !== null && !Number.isNaN(v))
  // Soma em décimos de milésimo para evitar erro de ponto flutuante.
  const sum = informed.reduce((acc, v) => acc + Math.round(v * 10_000), 0) / 10_000
  const allInformed = rows.length > 0 && informed.length === rows.length
  return { invalid, sum, allInformed, complete: allInformed && sum === 100, sumMismatch: allInformed && sum !== 100 }
}

export interface PropertyListParams {
  search: string
  status: PropertyStatus | null
  type: PropertyType | null
  purpose: OfferPurpose | null
  page: number
  pageSize: number
}

export type { BrokerRole, OfferStatus }
