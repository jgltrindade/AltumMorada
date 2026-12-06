import { z } from 'zod'
import { addressDtoSchema, addressFormSchema, addressToForm, addressToRequest, emptyAddress, type AddressDto } from '@/features/shared/address'
import { isValidDocument, onlyDigits, personTypeSchema, toOptionalText, type PersonType } from '@/lib/brazil'

/** Espelha Application/Owners/OwnerDtos.cs. */
export const ownerListItemSchema = z.object({
  id: z.number(),
  personType: personTypeSchema,
  name: z.string(),
  tradeName: z.string().nullable(),
  documentMasked: z.string(),
  email: z.string().nullable(),
  phone: z.string().nullable(),
  city: z.string().nullable(),
  state: z.string().nullable(),
  propertyCount: z.number(),
})
export type OwnerListItem = z.infer<typeof ownerListItemSchema>

export const ownerBankSchema = z.object({
  bankName: z.string().nullable(),
  bankBranch: z.string().nullable(),
  bankAccount: z.string().nullable(),
  bankAccountType: z.string().nullable(),
  pixKey: z.string().nullable(),
})
export type OwnerBank = z.infer<typeof ownerBankSchema>

export const ownerDetailSchema = z.object({
  id: z.number(),
  personType: personTypeSchema,
  name: z.string(),
  tradeName: z.string().nullable(),
  document: z.string(),
  documentIsMasked: z.boolean(),
  stateRegistration: z.string().nullable(),
  birthDate: z.string().nullable(),
  email: z.string().nullable(),
  phone: z.string().nullable(),
  whatsApp: z.string().nullable(),
  address: addressDtoSchema,
  notes: z.string().nullable(),
  bank: ownerBankSchema.nullable(),
  properties: z.array(z.object({ propertyId: z.number(), code: z.string(), title: z.string(), sharePercent: z.number().nullable(), startDate: z.string() })),
  createdAt: z.string(),
  version: z.number(),
})
export type OwnerDetail = z.infer<typeof ownerDetailSchema>

const text = (max: number) => z.string().trim().max(max, `Máximo de ${max} caracteres.`)

/** Espelha OwnerRequestValidator.cs. */
export const ownerFormSchema = z
  .object({
    personType: personTypeSchema,
    name: z.string().trim().min(1, 'Informe o nome.').max(150, 'Máximo de 150 caracteres.'),
    tradeName: text(150),
    document: z.string().trim().min(1, 'Informe o CPF/CNPJ.'),
    stateRegistration: text(30),
    birthDate: z.string(),
    email: text(200).refine((v) => v === '' || z.email().safeParse(v).success, 'E-mail inválido.'),
    phone: text(30),
    whatsApp: text(30),
    address: addressFormSchema,
    notes: text(2000),
    bankName: text(100),
    bankBranch: text(20),
    bankAccount: text(30),
    bankAccountType: text(30),
    pixKey: text(120),
  })
  .superRefine((v, ctx) => {
    if (v.document && !isValidDocument(v.personType, v.document))
      ctx.addIssue({ code: 'custom', path: ['document'], message: v.personType === 'Fisica' ? 'CPF inválido.' : 'CNPJ inválido.' })
  })
export type OwnerFormValues = z.input<typeof ownerFormSchema>

export const emptyOwnerForm: OwnerFormValues = {
  personType: 'Fisica', name: '', tradeName: '', document: '', stateRegistration: '', birthDate: '', email: '', phone: '', whatsApp: '',
  address: emptyAddress, notes: '', bankName: '', bankBranch: '', bankAccount: '', bankAccountType: '', pixKey: '',
}

export function ownerToForm(o: OwnerDetail): OwnerFormValues {
  return {
    personType: o.personType,
    name: o.name,
    tradeName: o.tradeName ?? '',
    document: o.document,
    stateRegistration: o.stateRegistration ?? '',
    birthDate: o.birthDate ?? '',
    email: o.email ?? '',
    phone: o.phone ?? '',
    whatsApp: o.whatsApp ?? '',
    address: addressToForm(o.address),
    notes: o.notes ?? '',
    bankName: o.bank?.bankName ?? '',
    bankBranch: o.bank?.bankBranch ?? '',
    bankAccount: o.bank?.bankAccount ?? '',
    bankAccountType: o.bank?.bankAccountType ?? '',
    pixKey: o.bank?.pixKey ?? '',
  }
}

export interface OwnerRequestBody {
  personType: PersonType
  name: string
  tradeName: string | null
  document: string
  stateRegistration: string | null
  birthDate: string | null
  email: string | null
  phone: string | null
  whatsApp: string | null
  address: AddressDto
  notes: string | null
  bank: OwnerBank | null
}

/** `includeBank`: só quem pode ver dados bancários os envia (o backend ignora para os demais). */
export function ownerFormToRequest(v: OwnerFormValues, includeBank: boolean): OwnerRequestBody {
  return {
    personType: v.personType,
    name: v.name.trim(),
    tradeName: toOptionalText(v.tradeName),
    document: onlyDigits(v.document),
    stateRegistration: toOptionalText(v.stateRegistration),
    birthDate: v.birthDate || null,
    email: toOptionalText(v.email),
    phone: toOptionalText(v.phone),
    whatsApp: toOptionalText(v.whatsApp),
    address: addressToRequest(v.address),
    notes: toOptionalText(v.notes),
    bank: includeBank
      ? {
          bankName: toOptionalText(v.bankName),
          bankBranch: toOptionalText(v.bankBranch),
          bankAccount: toOptionalText(v.bankAccount),
          bankAccountType: toOptionalText(v.bankAccountType),
          pixKey: toOptionalText(v.pixKey),
        }
      : null,
  }
}

export interface OwnerListParams {
  search: string
  page: number
  pageSize: number
}
