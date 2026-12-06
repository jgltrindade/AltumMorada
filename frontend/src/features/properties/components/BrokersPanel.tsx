import { AlertCircle, Loader2, Pencil, Plus, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { toast } from 'sonner'
import { LoadingBlock } from '@/components/feedback/States'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { BROKER_ROLE_LABEL, type BrokerRole } from '@/features/shared/real-estate'
import { formatDate } from '@/lib/format'
import { ApiError } from '@/services/http'
import { useBrokers, useSetPropertyBrokers } from '../hooks'
import type { PropertyDetail } from '../schemas'

const ROLES: BrokerRole[] = ['Captador', 'Responsavel']
const MAX_BROKERS = 10

export function BrokersPanel({ property, canManage }: { property: PropertyDetail; canManage: boolean }) {
  const [editing, setEditing] = useState(false)
  const current = property.brokers.filter((b) => b.endDate === null)
  const history = property.brokers.filter((b) => b.endDate !== null)

  return (
    <div className="space-y-6">
      {editing ? (
        <BrokersEditor property={property} onDone={() => setEditing(false)} />
      ) : (
        <section aria-labelledby="brokers-current" className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h3 id="brokers-current" className="text-sm font-medium">
              Corretores atribuídos
            </h3>
            {canManage && property.status !== 'Inativo' && (
              <Button size="sm" variant="outline" onClick={() => setEditing(true)}>
                <Pencil /> Editar atribuição
              </Button>
            )}
          </div>
          {current.length === 0 ? (
            <p className="rounded-lg border border-dashed px-4 py-6 text-center text-sm text-muted-foreground">
              Nenhum corretor atribuído. Corretores sem acesso amplo só veem imóveis atribuídos a eles ou em que são responsáveis por oferta.
            </p>
          ) : (
            <ul className="divide-y rounded-lg border text-sm">
              {current.map((b) => (
                <li key={b.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2.5">
                  <span className="font-medium">{b.brokerName}</span>
                  <span className="text-muted-foreground">
                    {BROKER_ROLE_LABEL[b.role]} · desde {formatDate(b.startDate)}
                  </span>
                </li>
              ))}
            </ul>
          )}
          {!canManage && <p className="text-xs text-muted-foreground">A atribuição de corretores é feita pela gestão.</p>}
        </section>
      )}

      {history.length > 0 && (
        <section aria-labelledby="brokers-history" className="space-y-2">
          <h3 id="brokers-history" className="text-sm font-medium">
            Atribuições anteriores
          </h3>
          <ul className="divide-y rounded-lg border text-sm text-muted-foreground">
            {history.map((b) => (
              <li key={b.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
                <span>
                  {b.brokerName} · {BROKER_ROLE_LABEL[b.role]}
                </span>
                <span>
                  {formatDate(b.startDate)} a {formatDate(b.endDate)}
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}

interface Row {
  key: number
  brokerId: string
  role: BrokerRole
}

function BrokersEditor({ property, onDone }: { property: PropertyDetail; onDone: () => void }) {
  const brokers = useBrokers()
  const save = useSetPropertyBrokers()
  const [rows, setRows] = useState<Row[]>(() =>
    property.brokers.filter((b) => b.endDate === null).map((b, i) => ({ key: i, brokerId: String(b.brokerId), role: b.role })),
  )
  const [nextKey, setNextKey] = useState(rows.length)
  const [error, setError] = useState<string | null>(null)

  // Corretores já atribuídos que deixaram de estar ativos continuam visíveis para poderem ser removidos.
  const options = [
    ...(brokers.data ?? []).map((b) => ({ id: b.id, name: b.name })),
    ...property.brokers
      .filter((b) => b.endDate === null && !(brokers.data ?? []).some((x) => x.id === b.brokerId))
      .map((b) => ({ id: b.brokerId, name: `${b.brokerName} (inativo)` })),
  ]

  const update = (key: number, change: Partial<Row>) => setRows((r) => r.map((x) => (x.key === key ? { ...x, ...change } : x)))
  const add = () => {
    setRows((r) => [...r, { key: nextKey, brokerId: '', role: 'Responsavel' }])
    setNextKey((k) => k + 1)
  }

  const onSave = async () => {
    setError(null)
    if (rows.some((r) => !r.brokerId)) {
      setError('Selecione o corretor de cada linha ou remova as linhas vazias.')
      return
    }
    const pairs = rows.map((r) => `${r.brokerId}:${r.role}`)
    if (new Set(pairs).size !== pairs.length) {
      setError('O mesmo corretor aparece mais de uma vez com o mesmo papel.')
      return
    }
    try {
      await save.mutateAsync({ id: property.id, version: property.version, brokers: rows.map((r) => ({ brokerId: Number(r.brokerId), role: r.role })) })
      toast.success('Corretores do imóvel atualizados.')
      onDone()
    } catch (e) {
      if (e instanceof ApiError && e.status === 409) setError('O imóvel foi alterado por outra pessoa. Cancele e abra a edição novamente.')
      else setError(e instanceof ApiError ? e.message : 'Não foi possível salvar os corretores.')
    }
  }

  return (
    <section aria-labelledby="brokers-editor" className="space-y-4 rounded-lg border p-4">
      <h3 id="brokers-editor" className="text-sm font-medium">
        Editar atribuição de corretores
      </h3>
      {error && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}
      {brokers.isPending ? (
        <LoadingBlock rows={2} />
      ) : brokers.isError ? (
        <p className="text-sm text-destructive">Não foi possível carregar a lista de corretores.</p>
      ) : (
        <>
          {rows.length === 0 && <p className="text-sm text-muted-foreground">Nenhum corretor atribuído.</p>}
          <ul className="space-y-2">
            {rows.map((r, i) => (
              <li key={r.key} className="flex flex-wrap items-center gap-2">
                <Select value={r.brokerId} onValueChange={(v) => update(r.key, { brokerId: v })}>
                  <SelectTrigger className="min-w-0 flex-1" aria-label={`Corretor ${i + 1}`}>
                    <SelectValue placeholder="Selecione o corretor" />
                  </SelectTrigger>
                  <SelectContent>
                    {options.map((b) => (
                      <SelectItem key={b.id} value={String(b.id)}>
                        {b.name}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
                <Select value={r.role} onValueChange={(v) => update(r.key, { role: v as BrokerRole })}>
                  <SelectTrigger className="w-40" aria-label={`Papel do corretor ${i + 1}`}>
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {ROLES.map((role) => (
                      <SelectItem key={role} value={role}>
                        {BROKER_ROLE_LABEL[role]}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
                <Button size="icon" variant="ghost" aria-label={`Remover corretor ${i + 1}`} onClick={() => setRows((x) => x.filter((y) => y.key !== r.key))}>
                  <Trash2 />
                </Button>
              </li>
            ))}
          </ul>
          {options.length === 0 ? (
            <p className="text-sm text-muted-foreground">Não há usuários ativos com o perfil Corretor.</p>
          ) : (
            <Button size="sm" variant="ghost" onClick={add} disabled={rows.length >= MAX_BROKERS}>
              <Plus /> Adicionar corretor
            </Button>
          )}
        </>
      )}
      <div className="flex justify-end gap-2">
        <Button variant="outline" onClick={onDone} disabled={save.isPending}>
          Cancelar
        </Button>
        <Button onClick={() => void onSave()} disabled={save.isPending || brokers.isPending}>
          {save.isPending && <Loader2 className="animate-spin" />}
          Salvar corretores
        </Button>
      </div>
    </section>
  )
}
