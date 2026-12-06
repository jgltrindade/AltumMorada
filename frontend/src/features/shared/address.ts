import { z } from 'zod'
import { BRAZIL_STATES, onlyDigits } from '@/lib/brazil'

/** Espelha Application/Common/AddressDto.cs. */
export const addressDtoSchema = z.object({
  street: z.string().nullable(),
  number: z.string().nullable(),
  complement: z.string().nullable(),
  district: z.string().nullable(),
  city: z.string().nullable(),
  state: z.string().nullable(),
  zipCode: z.string().nullable(),
})
export type AddressDto = z.infer<typeof addressDtoSchema>

/** Mesmos limites de AddressValidator.cs. */
export const addressFormSchema = z.object({
  street: z.string().trim().max(150, 'Máximo de 150 caracteres.'),
  number: z.string().trim().max(20, 'Máximo de 20 caracteres.'),
  complement: z.string().trim().max(100, 'Máximo de 100 caracteres.'),
  district: z.string().trim().max(100, 'Máximo de 100 caracteres.'),
  city: z.string().trim().max(100, 'Máximo de 100 caracteres.'),
  state: z.union([z.enum(BRAZIL_STATES), z.literal('')]),
  zipCode: z.string().refine((v) => v.trim() === '' || onlyDigits(v).length === 8, 'CEP deve ter 8 dígitos.'),
})
export type AddressForm = z.input<typeof addressFormSchema>

export const emptyAddress: AddressForm = { street: '', number: '', complement: '', district: '', city: '', state: '', zipCode: '' }

export function addressToForm(a: AddressDto | null | undefined): AddressForm {
  if (!a) return emptyAddress
  const state = BRAZIL_STATES.find((s) => s === a.state?.toUpperCase()) ?? ''
  return {
    street: a.street ?? '',
    number: a.number ?? '',
    complement: a.complement ?? '',
    district: a.district ?? '',
    city: a.city ?? '',
    state,
    zipCode: a.zipCode ?? '',
  }
}

export function addressToRequest(a: AddressForm): AddressDto {
  const opt = (s: string) => (s.trim() ? s.trim() : null)
  return {
    street: opt(a.street),
    number: opt(a.number),
    complement: opt(a.complement),
    district: opt(a.district),
    city: opt(a.city),
    state: a.state || null,
    zipCode: a.zipCode.trim() ? onlyDigits(a.zipCode) : null,
  }
}

/** Endereço em uma linha para listas e cabeçalhos. */
export function formatAddress(a: AddressDto | null | undefined): string {
  if (!a) return '—'
  const line1 = [a.street, a.number].filter(Boolean).join(', ')
  const line2 = [a.district, [a.city, a.state].filter(Boolean).join('/')].filter(Boolean).join(' · ')
  return [line1, a.complement, line2].filter(Boolean).join(' — ') || '—'
}
