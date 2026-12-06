import { Plus, Trash2, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { ClientPicker } from '@/features/commercial/components/Pickers'
import { decimalToInput } from '@/lib/brazil'
import type { PartyRow } from '../forms'
import { PARTY_ROLE_LABEL, type PartyRole } from '../schemas'

export interface OwnerOption {
  ownerId: number
  ownerName: string
  sharePercent: number | null
}

const CLIENT_ROLES = ['Locatario', 'Fiador', 'Procurador'] as const satisfies readonly PartyRole[]

/**
 * Edição das partes do contrato. Locadores são escolhidos entre os proprietários vigentes do imóvel (com participação);
 * locatários, fiadores e procuradores entre os clientes cadastrados.
 */
export function PartiesEditor({ rows, onChange, owners }: { rows: PartyRow[]; onChange: (rows: PartyRow[]) => void; owners: readonly OwnerOption[] }) {
  const [adding, setAdding] = useState(false)
  const [newRole, setNewRole] = useState<(typeof CLIENT_ROLES)[number]>('Locatario')
  const landlords = rows.filter((r) => r.role === 'Locador')
  const others = rows.filter((r) => r.role !== 'Locador')
  const availableOwners = owners.filter((o) => !landlords.some((l) => l.ownerId === o.ownerId))

  const patch = (key: string, change: Partial<PartyRow>) => onChange(rows.map((r) => (r.key === key ? { ...r, ...change } : r)))
  const remove = (key: string) => onChange(rows.filter((r) => r.key !== key))

  const addOwner = (ownerId: string) => {
    const owner = owners.find((o) => String(o.ownerId) === ownerId)
    if (!owner) return
    onChange([
      ...rows,
      { key: `Locador--${owner.ownerId}`, role: 'Locador', clientId: null, ownerId: owner.ownerId, name: owner.ownerName, share: decimalToInput(owner.sharePercent, 4), isPrimary: landlords.length === 0 },
    ])
  }

  const addClient = (client: { id: number; name: string }) => {
    if (rows.some((r) => r.role === newRole && r.clientId === client.id)) return setAdding(false)
    const first = !rows.some((r) => r.role === newRole)
    onChange([...rows, { key: `${newRole}-${client.id}-`, role: newRole, clientId: client.id, ownerId: null, name: client.name, share: '', isPrimary: first }])
    setAdding(false)
  }

  const setPrimary = (row: PartyRow) => onChange(rows.map((r) => (r.role === row.role ? { ...r, isPrimary: r.key === row.key } : r)))

  return (
    <div className="space-y-5">
      <section className="space-y-2" aria-label="Locadores">
        <div className="flex items-center justify-between gap-2">
          <h3 className="text-sm font-medium">Locadores</h3>
          {availableOwners.length > 0 && (
            <Select value="" onValueChange={addOwner}>
              <SelectTrigger size="sm" className="w-56" aria-label="Adicionar locador">
                <SelectValue placeholder="Adicionar proprietário" />
              </SelectTrigger>
              <SelectContent>
                {availableOwners.map((o) => (
                  <SelectItem key={o.ownerId} value={String(o.ownerId)}>
                    {o.ownerName}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          )}
        </div>
        {landlords.length === 0 ? (
          <p className="rounded-md border border-dashed px-3 py-2 text-sm text-muted-foreground">
            {owners.length === 0 ? 'O imóvel não tem proprietários vigentes.' : 'Nenhum locador informado.'}
          </p>
        ) : (
          <ul className="divide-y rounded-md border">
            {landlords.map((l) => (
              <li key={l.key} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                <span className="min-w-0 flex-1 truncate font-medium">{l.name}</span>
                <label className="flex items-center gap-2 text-xs text-muted-foreground">
                  Participação (%)
                  <Input value={l.share} onChange={(e) => patch(l.key, { share: e.target.value })} inputMode="decimal" className="h-8 w-24" aria-label={`Participação de ${l.name}`} />
                </label>
                <Button type="button" variant="ghost" size="icon" className="size-8" onClick={() => remove(l.key)} aria-label={`Remover ${l.name}`}>
                  <Trash2 />
                </Button>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="space-y-2" aria-label="Locatários, fiadores e procuradores">
        <div className="flex items-center justify-between gap-2">
          <h3 className="text-sm font-medium">Locatários, fiadores e procuradores</h3>
          {!adding && (
            <Button type="button" variant="outline" size="sm" onClick={() => setAdding(true)}>
              <UserPlus /> Adicionar
            </Button>
          )}
        </div>
        {others.length === 0 && !adding && <p className="rounded-md border border-dashed px-3 py-2 text-sm text-muted-foreground">Nenhum locatário informado.</p>}
        {others.length > 0 && (
          <ul className="divide-y rounded-md border">
            {others.map((p) => (
              <li key={p.key} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                <span className="min-w-0 flex-1">
                  <span className="block truncate font-medium">{p.name}</span>
                  <span className="text-xs text-muted-foreground">{PARTY_ROLE_LABEL[p.role]}</span>
                </span>
                {p.role === 'Locatario' && (
                  <label className="flex items-center gap-2 text-xs text-muted-foreground">
                    <Checkbox checked={p.isPrimary} onCheckedChange={() => setPrimary(p)} aria-label={`${p.name} é o locatário principal`} />
                    Principal
                  </label>
                )}
                <Button type="button" variant="ghost" size="icon" className="size-8" onClick={() => remove(p.key)} aria-label={`Remover ${p.name}`}>
                  <Trash2 />
                </Button>
              </li>
            ))}
          </ul>
        )}
        {adding && (
          <div className="space-y-2 rounded-md border p-3">
            <div className="flex items-center justify-between gap-2">
              <Select value={newRole} onValueChange={(v) => setNewRole(v as (typeof CLIENT_ROLES)[number])}>
                <SelectTrigger size="sm" className="w-40" aria-label="Papel da parte">
                  <SelectValue />
                </SelectTrigger>
                <SelectContent>
                  {CLIENT_ROLES.map((r) => (
                    <SelectItem key={r} value={r}>
                      {PARTY_ROLE_LABEL[r]}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
              <Button type="button" variant="ghost" size="sm" onClick={() => setAdding(false)}>
                Cancelar
              </Button>
            </div>
            <ClientPicker selectedId={null} onSelect={addClient} />
            <p className="flex items-center gap-1 text-xs text-muted-foreground">
              <Plus className="size-3" /> Escolha o cliente para incluí-lo no papel selecionado.
            </p>
          </div>
        )}
      </section>
    </div>
  )
}
