import { z } from 'zod'
import { addressDtoSchema, addressFormSchema, addressToForm, addressToRequest, emptyAddress, type AddressDto } from '@/features/shared/address'
import { propertyTypeSchema, type PropertyType } from '@/features/shared/real-estate'
import {
  isValidDocument,
  onlyDigits,
  optionalDecimal,
  optionalInt,
  personTypeSchema,
  decimalToInput,
  toOptionalInt,
  toOptionalNumber,
  toOptionalText,
  type PersonType,
} from '@/lib/brazil'

export const contactTypeSchema = z.enum(['Telefone', 'WhatsApp', 'Email'])
export type ContactType = z.infer<typeof contactTypeSchema>
export const CONTACT_TYPE_LABEL: Record<ContactType, string> = { Telefone: 'Telefone', WhatsApp: 'WhatsApp', Email: 'E-mail' }

export const clientAddressTypeSchema = z.enum(['Residencial', 'Comercial', 'Correspondencia'])
export type ClientAddressType = z.infer<typeof clientAddressTypeSchema>
export const CLIENT_ADDRESS_TYPE_LABEL: Record<ClientAddressType, string> = { Residencial: 'Residencial', Comercial: 'Comercial', Correspondencia: 'Correspondência' }

export const interestPurposeSchema = z.enum(['Compra', 'Locacao'])
export type InterestPurpose = z.infer<typeof interestPurposeSchema>
export const INTEREST_PURPOSE_LABEL: Record<InterestPurpose, string> = { Compra: 'Compra', Locacao: 'Locação' }

export const CLIENT_ROLES = [
  { key: 'isBuyer', label: 'Comprador', filter: 'buyer' },
  { key: 'isTenant', label: 'Locatário', filter: 'tenant' },
  { key: 'isGuarantor', label: 'Fiador', filter: 'guarantor' },
  { key: 'isInvestor', label: 'Investidor', filter: 'investor' },
] as const
export type ClientRoleFilter = (typeof CLIENT_ROLES)[number]['filter']

/** Espelha Application/Clients/ClientDtos.cs. */
export const clientListItemSchema = z.object({
  id: z.number(),
  personType: personTypeSchema,
  name: z.string(),
  documentMasked: z.string().nullable(),
  email: z.string().nullable(),
  phone: z.string().nullable(),
  city: z.string().nullable(),
  isBuyer: z.boolean(),
  isTenant: z.boolean(),
  isGuarantor: z.boolean(),
  isInvestor: z.boolean(),
  activeInterests: z.number(),
  createdAt: z.string(),
})
export type ClientListItem = z.infer<typeof clientListItemSchema>

const contactSchema = z.object({ type: contactTypeSchema, value: z.string(), isPrimary: z.boolean(), label: z.string().nullable() })
const clientAddressSchema = z.object({ type: clientAddressTypeSchema, address: addressDtoSchema, isPrimary: z.boolean() })
const interestSchema = z.object({
  purpose: interestPurposeSchema,
  propertyTypes: z.array(propertyTypeSchema),
  cities: z.array(z.string()),
  districts: z.array(z.string()),
  priceMin: z.number().nullable(),
  priceMax: z.number().nullable(),
  bedroomsMin: z.number().nullable(),
  parkingMin: z.number().nullable(),
  notes: z.string().nullable(),
  isActive: z.boolean(),
})

export const clientDetailSchema = z.object({
  id: z.number(),
  personType: personTypeSchema,
  name: z.string(),
  tradeName: z.string().nullable(),
  document: z.string().nullable(),
  birthDate: z.string().nullable(),
  isBuyer: z.boolean(),
  isTenant: z.boolean(),
  isGuarantor: z.boolean(),
  isInvestor: z.boolean(),
  notes: z.string().nullable(),
  contacts: z.array(contactSchema),
  addresses: z.array(clientAddressSchema),
  interests: z.array(interestSchema),
  createdAt: z.string(),
  version: z.number(),
})
export type ClientDetail = z.infer<typeof clientDetailSchema>

export const clientDuplicateSchema = z.object({ id: z.number(), name: z.string(), matchedBy: z.array(z.string()) })
export type ClientDuplicate = z.infer<typeof clientDuplicateSchema>

// ---------------- Formulário ----------------

const text = (max: number) => z.string().trim().max(max, `Máximo de ${max} caracteres.`)
const splitList = (s: string) => s.split(',').map((x) => x.trim()).filter(Boolean)

const contactFormSchema = z
  .object({ type: contactTypeSchema, value: z.string().trim().min(1, 'Informe o contato.').max(200), isPrimary: z.boolean(), label: text(50) })
  .superRefine((c, ctx) => {
    if (c.type === 'Email' && !z.email().safeParse(c.value).success) ctx.addIssue({ code: 'custom', path: ['value'], message: 'E-mail inválido.' })
    if (c.type !== 'Email') {
      let digits = onlyDigits(c.value)
      if ((digits.length === 12 || digits.length === 13) && digits.startsWith('55')) digits = digits.slice(2)
      if (digits.length < 10 || digits.length > 11) ctx.addIssue({ code: 'custom', path: ['value'], message: 'Use DDD + número (10 ou 11 dígitos).' })
    }
  })

const interestFormSchema = z
  .object({
    purpose: interestPurposeSchema,
    propertyTypes: z.array(propertyTypeSchema),
    cities: text(500),
    districts: text(500),
    priceMin: optionalDecimal({ label: 'Preço mínimo' }),
    priceMax: optionalDecimal({ label: 'Preço máximo' }),
    bedroomsMin: optionalInt({ max: 20, label: 'Quartos' }),
    parkingMin: optionalInt({ max: 20, label: 'Vagas' }),
    notes: text(500),
    isActive: z.boolean(),
  })
  .superRefine((i, ctx) => {
    const min = toOptionalNumber(i.priceMin)
    const max = toOptionalNumber(i.priceMax)
    if (min !== null && max !== null && min > max) ctx.addIssue({ code: 'custom', path: ['priceMax'], message: 'O preço máximo deve ser maior ou igual ao mínimo.' })
  })

/** Espelha ClientRequestValidator.cs. */
export const clientFormSchema = z
  .object({
    personType: personTypeSchema,
    name: z.string().trim().min(1, 'Informe o nome.').max(150, 'Máximo de 150 caracteres.'),
    tradeName: text(150),
    document: z.string().trim(),
    birthDate: z.string(),
    isBuyer: z.boolean(),
    isTenant: z.boolean(),
    isGuarantor: z.boolean(),
    isInvestor: z.boolean(),
    notes: text(2000),
    contacts: z.array(contactFormSchema).max(20, 'Máximo de 20 contatos.'),
    addresses: z.array(z.object({ type: clientAddressTypeSchema, address: addressFormSchema, isPrimary: z.boolean() })).max(5, 'Máximo de 5 endereços.'),
    interests: z.array(interestFormSchema).max(10, 'Máximo de 10 interesses.'),
  })
  .superRefine((v, ctx) => {
    if (v.document && !isValidDocument(v.personType, v.document))
      ctx.addIssue({ code: 'custom', path: ['document'], message: v.personType === 'Fisica' ? 'CPF inválido.' : 'CNPJ inválido.' })
  })
export type ClientFormValues = z.input<typeof clientFormSchema>
export type ContactFormValues = ClientFormValues['contacts'][number]
export type InterestFormValues = ClientFormValues['interests'][number]

export const newContact = (type: ContactType = 'WhatsApp'): ContactFormValues => ({ type, value: '', isPrimary: false, label: '' })
export const newAddress = (): ClientFormValues['addresses'][number] => ({ type: 'Residencial', address: emptyAddress, isPrimary: false })
export const newInterest = (): InterestFormValues => ({
  purpose: 'Compra', propertyTypes: [], cities: '', districts: '', priceMin: '', priceMax: '', bedroomsMin: '', parkingMin: '', notes: '', isActive: true,
})

export const emptyClientForm: ClientFormValues = {
  personType: 'Fisica', name: '', tradeName: '', document: '', birthDate: '', isBuyer: false, isTenant: false, isGuarantor: false, isInvestor: false,
  notes: '', contacts: [newContact()], addresses: [], interests: [],
}

export function clientToForm(c: ClientDetail): ClientFormValues {
  return {
    personType: c.personType,
    name: c.name,
    tradeName: c.tradeName ?? '',
    document: c.document ?? '',
    birthDate: c.birthDate ?? '',
    isBuyer: c.isBuyer,
    isTenant: c.isTenant,
    isGuarantor: c.isGuarantor,
    isInvestor: c.isInvestor,
    notes: c.notes ?? '',
    contacts: c.contacts.map((k) => ({ type: k.type, value: k.value, isPrimary: k.isPrimary, label: k.label ?? '' })),
    addresses: c.addresses.map((a) => ({ type: a.type, address: addressToForm(a.address), isPrimary: a.isPrimary })),
    interests: c.interests.map((i) => ({
      purpose: i.purpose,
      propertyTypes: i.propertyTypes,
      cities: i.cities.join(', '),
      districts: i.districts.join(', '),
      priceMin: decimalToInput(i.priceMin),
      priceMax: decimalToInput(i.priceMax),
      bedroomsMin: i.bedroomsMin?.toString() ?? '',
      parkingMin: i.parkingMin?.toString() ?? '',
      notes: i.notes ?? '',
      isActive: i.isActive,
    })),
  }
}

export interface ClientRequestBody {
  personType: PersonType
  name: string
  tradeName: string | null
  document: string | null
  birthDate: string | null
  isBuyer: boolean
  isTenant: boolean
  isGuarantor: boolean
  isInvestor: boolean
  notes: string | null
  contacts: { type: ContactType; value: string; isPrimary: boolean; label: string | null }[]
  addresses: { type: ClientAddressType; address: AddressDto; isPrimary: boolean }[]
  interests: {
    purpose: InterestPurpose
    propertyTypes: PropertyType[]
    cities: string[]
    districts: string[]
    priceMin: number | null
    priceMax: number | null
    bedroomsMin: number | null
    parkingMin: number | null
    notes: string | null
    isActive: boolean
  }[]
}

export function clientFormToRequest(v: ClientFormValues): ClientRequestBody {
  return {
    personType: v.personType,
    name: v.name.trim(),
    tradeName: toOptionalText(v.tradeName),
    document: v.document.trim() ? onlyDigits(v.document) : null,
    birthDate: v.birthDate || null,
    isBuyer: v.isBuyer,
    isTenant: v.isTenant,
    isGuarantor: v.isGuarantor,
    isInvestor: v.isInvestor,
    notes: toOptionalText(v.notes),
    contacts: v.contacts.map((c) => ({ type: c.type, value: c.value.trim(), isPrimary: c.isPrimary, label: toOptionalText(c.label) })),
    addresses: v.addresses.map((a) => ({ type: a.type, address: addressToRequest(a.address), isPrimary: a.isPrimary })),
    interests: v.interests.map((i) => ({
      purpose: i.purpose,
      propertyTypes: i.propertyTypes,
      cities: splitList(i.cities),
      districts: splitList(i.districts),
      priceMin: toOptionalNumber(i.priceMin),
      priceMax: toOptionalNumber(i.priceMax),
      bedroomsMin: toOptionalInt(i.bedroomsMin),
      parkingMin: toOptionalInt(i.parkingMin),
      notes: toOptionalText(i.notes),
      isActive: i.isActive,
    })),
  }
}

/** Valores para a consulta de duplicidade (somente os que já parecem completos). */
export function duplicateProbe(v: Pick<ClientFormValues, 'personType' | 'document' | 'contacts'>) {
  const document = v.document && isValidDocument(v.personType, v.document) ? onlyDigits(v.document) : ''
  const emails = v.contacts.filter((c) => c.type === 'Email' && z.email().safeParse(c.value.trim()).success).map((c) => c.value.trim().toLowerCase())
  const phones = v.contacts.filter((c) => c.type !== 'Email' && onlyDigits(c.value).length >= 10).map((c) => onlyDigits(c.value))
  return { document, emails: emails.join(','), phones: phones.join(',') }
}

export interface ClientListParams {
  search: string
  role: ClientRoleFilter | null
  page: number
  pageSize: number
}
