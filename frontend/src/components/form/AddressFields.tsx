import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import type { AddressForm } from '@/features/shared/address'
import { BRAZIL_STATES } from '@/lib/brazil'

const NO_STATE = '__none'

export type AddressErrors = Partial<Record<keyof AddressForm, { message?: string } | undefined>>

/**
 * Campos de endereço controlados (uso com `Controller` do react-hook-form).
 * `required` marca logradouro, cidade e UF como obrigatórios (validação continua no schema).
 */
export function AddressFields({
  idPrefix,
  value,
  onChange,
  errors,
  required = false,
}: {
  idPrefix: string
  value: AddressForm
  onChange: (value: AddressForm) => void
  errors?: AddressErrors | undefined
  required?: boolean
}) {
  const set = (key: keyof AddressForm) => (v: string) => onChange({ ...value, [key]: v })
  const err = (key: keyof AddressForm) => errors?.[key]?.message
  const id = (key: string) => `${idPrefix}-${key}`

  return (
    <div className="grid gap-4 sm:grid-cols-6">
      <FormField id={id('zip')} label="CEP" error={err('zipCode')} className="sm:col-span-2">
        <Input inputMode="numeric" autoComplete="off" value={value.zipCode} onChange={(e) => set('zipCode')(e.target.value)} {...fieldA11y(id('zip'), err('zipCode'))} />
      </FormField>
      <FormField id={id('street')} label="Logradouro" required={required} error={err('street')} className="sm:col-span-4">
        <Input autoComplete="off" value={value.street} onChange={(e) => set('street')(e.target.value)} {...fieldA11y(id('street'), err('street'))} />
      </FormField>
      <FormField id={id('number')} label="Número" error={err('number')} className="sm:col-span-2">
        <Input autoComplete="off" value={value.number} onChange={(e) => set('number')(e.target.value)} {...fieldA11y(id('number'), err('number'))} />
      </FormField>
      <FormField id={id('complement')} label="Complemento" error={err('complement')} className="sm:col-span-4">
        <Input autoComplete="off" value={value.complement} onChange={(e) => set('complement')(e.target.value)} {...fieldA11y(id('complement'), err('complement'))} />
      </FormField>
      <FormField id={id('district')} label="Bairro" error={err('district')} className="sm:col-span-2">
        <Input autoComplete="off" value={value.district} onChange={(e) => set('district')(e.target.value)} {...fieldA11y(id('district'), err('district'))} />
      </FormField>
      <FormField id={id('city')} label="Cidade" required={required} error={err('city')} className="sm:col-span-3">
        <Input autoComplete="off" value={value.city} onChange={(e) => set('city')(e.target.value)} {...fieldA11y(id('city'), err('city'))} />
      </FormField>
      <FormField id={id('state')} label="UF" required={required} error={err('state')} className="sm:col-span-1">
        <Select value={value.state || NO_STATE} onValueChange={(v) => onChange({ ...value, state: v === NO_STATE ? '' : (v as AddressForm['state']) })}>
          <SelectTrigger className="w-full" {...fieldA11y(id('state'), err('state'))}>
            <SelectValue placeholder="—" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={NO_STATE}>—</SelectItem>
            {BRAZIL_STATES.map((uf) => (
              <SelectItem key={uf} value={uf}>
                {uf}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </FormField>
    </div>
  )
}
