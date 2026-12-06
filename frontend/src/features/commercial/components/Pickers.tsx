import { Check, Loader2 } from 'lucide-react'
import { useState, type ReactNode } from 'react'
import { SearchInput } from '@/components/data/SearchInput'
import { useClients } from '@/features/clients/hooks'
import { OFFER_PURPOSE_LABEL, type OfferPurpose } from '@/features/shared/real-estate'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { errorMessage } from '@/lib/errors'
import { formatCurrency } from '@/lib/format'
import { cn } from '@/lib/utils'
import { useAvailableOffers } from '../hooks'
import type { AvailableOffer } from '../schemas'

export function PickerList<T>({
  items,
  isPending,
  error,
  emptyText,
  selectedId,
  getId,
  render,
  onSelect,
  label,
}: {
  items: T[] | undefined
  isPending: boolean
  error: unknown
  emptyText: string
  selectedId: number | null
  getId: (item: T) => number
  render: (item: T) => ReactNode
  onSelect: (item: T) => void
  label: string
}) {
  if (isPending)
    return (
      <p className="flex items-center gap-2 px-1 py-3 text-sm text-muted-foreground" role="status">
        <Loader2 className="size-4 animate-spin" /> Carregando…
      </p>
    )
  if (error) return <p className="px-1 py-3 text-sm text-destructive">{errorMessage(error)}</p>
  if (!items || items.length === 0) return <p className="px-1 py-3 text-sm text-muted-foreground">{emptyText}</p>
  return (
    <ul className="max-h-56 divide-y overflow-y-auto rounded-md border" role="listbox" aria-label={label}>
      {items.map((item) => {
        const selected = getId(item) === selectedId
        return (
          <li key={getId(item)} role="option" aria-selected={selected}>
            <button
              type="button"
              onClick={() => onSelect(item)}
              className={cn('flex w-full items-center gap-3 px-3 py-2 text-left text-sm hover:bg-muted/60', selected && 'bg-primary/5')}
            >
              <span className="min-w-0 flex-1">{render(item)}</span>
              {selected && <Check className="size-4 shrink-0 text-primary" />}
            </button>
          </li>
        )
      })}
    </ul>
  )
}

/** Escolha de oferta disponível/reservada (vitrine: qualquer corretor pode negociar o que está anunciado). */
export function OfferPicker({
  purpose,
  selected,
  onSelect,
}: {
  purpose: OfferPurpose | null
  selected: AvailableOffer | null
  onSelect: (offer: AvailableOffer) => void
}) {
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search)
  const offers = useAvailableOffers(debounced, purpose, true)
  return (
    <div className="space-y-2">
      <SearchInput value={search} onChange={setSearch} placeholder="Código, título, bairro ou cidade" label="Buscar imóvel" />
      <PickerList
        label="Ofertas disponíveis"
        items={offers.data}
        isPending={offers.isPending}
        error={offers.error}
        emptyText="Nenhuma oferta disponível encontrada."
        selectedId={selected?.offerId ?? null}
        getId={(o) => o.offerId}
        onSelect={onSelect}
        render={(o) => (
          <>
            <span className="block truncate font-medium">
              {o.propertyCode} · {o.propertyTitle}
            </span>
            <span className="block truncate text-xs text-muted-foreground">
              {OFFER_PURPOSE_LABEL[o.purpose]} · {formatCurrency(o.price)}
              {o.status === 'Reservada' ? ' · reservada' : ''}
              {o.district || o.city ? ` · ${[o.district, o.city].filter(Boolean).join(', ')}` : ''}
            </span>
          </>
        )}
      />
    </div>
  )
}

/** Escolha de cliente entre os acessíveis ao usuário. */
export function ClientPicker({ selectedId, onSelect }: { selectedId: number | null; onSelect: (client: { id: number; name: string }) => void }) {
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search)
  const clients = useClients({ search: debounced, role: null, page: 1, pageSize: 20 })
  return (
    <div className="space-y-2">
      <SearchInput value={search} onChange={setSearch} placeholder="Nome, documento, e-mail ou telefone" label="Buscar cliente" />
      <PickerList
        label="Clientes"
        items={clients.data?.items}
        isPending={clients.isPending}
        error={clients.error}
        emptyText="Nenhum cliente encontrado."
        selectedId={selectedId}
        getId={(c) => c.id}
        onSelect={(c) => onSelect({ id: c.id, name: c.name })}
        render={(c) => (
          <>
            <span className="block truncate font-medium">{c.name}</span>
            <span className="block truncate text-xs text-muted-foreground">{c.phone ?? c.email ?? 'Sem contato'}</span>
          </>
        )}
      />
    </div>
  )
}
