import { AlertCircle, Loader2, Pencil, Plus, Trash2, UserPlus } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { SearchInput } from '@/components/data/SearchInput'
import { LoadingBlock } from '@/components/feedback/States'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { useOwners } from '@/features/owners/hooks'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { decimalToInput, parseDecimal } from '@/lib/brazil'
import { formatDate, formatPercent } from '@/lib/format'
import { cn } from '@/lib/utils'
import { ApiError } from '@/services/http'
import { useSetPropertyOwners } from '../hooks'
import { summarizeShares, type OwnerShareRow, type PropertyDetail } from '../schemas'
import { CompositionBadge } from './badges'

export function OwnersPanel({ property, canWrite, canReadOwners }: { property: PropertyDetail; canWrite: boolean; canReadOwners: boolean }) {
  const [editing, setEditing] = useState(false)
  const current = property.owners.filter((o) => o.endDate === null)
  const history = property.owners.filter((o) => o.endDate !== null)

  return (
    <div className="space-y-6">
      {editing ? (
        <OwnersEditor property={property} onDone={() => setEditing(false)} />
      ) : (
        <section aria-labelledby="owners-current" className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <h3 id="owners-current" className="text-sm font-medium">
                Proprietários atuais
              </h3>
              <CompositionBadge composition={property.composition} />
            </div>
            {canWrite && property.status !== 'Inativo' && (
              <Button size="sm" variant="outline" onClick={() => setEditing(true)}>
                <Pencil /> Editar composição
              </Button>
            )}
          </div>
          {current.length === 0 ? (
            <p className="rounded-lg border border-dashed px-4 py-6 text-center text-sm text-muted-foreground">
              Nenhum proprietário vinculado. Contratos de locação exigem composição completa (participações somando 100%).
            </p>
          ) : (
            <ul className="divide-y rounded-lg border text-sm">
              {current.map((o) => (
                <li key={o.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2.5">
                  <div className="min-w-0">
                    <div className="truncate font-medium">
                      {canReadOwners ? (
                        <Link to={`/proprietarios?q=${encodeURIComponent(o.ownerName)}`} className="hover:underline">
                          {o.ownerName}
                        </Link>
                      ) : (
                        o.ownerName
                      )}
                    </div>
                    <div className="text-xs text-muted-foreground">
                      {o.documentMasked} · desde {formatDate(o.startDate)}
                    </div>
                  </div>
                  <span className={cn('tabular-nums', o.sharePercent === null && 'italic text-muted-foreground')}>{formatPercent(o.sharePercent)}</span>
                </li>
              ))}
            </ul>
          )}
        </section>
      )}

      {history.length > 0 && (
        <section aria-labelledby="owners-history" className="space-y-2">
          <h3 id="owners-history" className="text-sm font-medium">
            Histórico de titularidade
          </h3>
          <ul className="divide-y rounded-lg border text-sm text-muted-foreground">
            {history.map((o) => (
              <li key={o.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2">
                <span>
                  {o.ownerName} · {o.documentMasked}
                </span>
                <span>
                  {formatPercent(o.sharePercent)} · {formatDate(o.startDate)} a {formatDate(o.endDate)}
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}

function OwnersEditor({ property, onDone }: { property: PropertyDetail; onDone: () => void }) {
  const [rows, setRows] = useState<OwnerShareRow[]>(() =>
    property.owners
      .filter((o) => o.endDate === null)
      .map((o) => ({ ownerId: o.ownerId, ownerName: o.ownerName, documentMasked: o.documentMasked, share: o.sharePercent === null ? '' : decimalToInput(o.sharePercent, 4) })),
  )
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search.trim())
  const candidates = useOwners({ search: debounced, page: 1, pageSize: 8 }, debounced.length >= 2)
  const save = useSetPropertyOwners()
  const [error, setError] = useState<string | null>(null)
  const summary = summarizeShares(rows)

  const add = (o: { id: number; name: string; documentMasked: string }) => {
    setRows((r) => [...r, { ownerId: o.id, ownerName: o.name, documentMasked: o.documentMasked, share: '' }])
    setSearch('')
  }
  const setShare = (ownerId: number, share: string) => setRows((r) => r.map((x) => (x.ownerId === ownerId ? { ...x, share } : x)))
  const remove = (ownerId: number) => setRows((r) => r.filter((x) => x.ownerId !== ownerId))
  const splitEqually = () => {
    if (rows.length === 0) return
    // Divide em partes iguais com 4 casas; a diferença de arredondamento vai para o primeiro.
    const base = Math.floor(1_000_000 / rows.length) / 10_000
    const first = Math.round((100 - base * (rows.length - 1)) * 10_000) / 10_000
    setRows((r) => r.map((x, i) => ({ ...x, share: decimalToInput(i === 0 ? first : base, 4) })))
  }

  const onSave = async () => {
    setError(null)
    if (summary.invalid) {
      setError('Cada participação deve ser maior que 0 e no máximo 100, com até 4 casas decimais.')
      return
    }
    if (summary.sumMismatch) {
      setError(`As participações somam ${formatPercent(summary.sum)}; a soma deve ser exatamente 100%. Deixe em branco as que ainda não foram definidas.`)
      return
    }
    try {
      await save.mutateAsync({
        id: property.id,
        version: property.version,
        owners: rows.map((r) => ({ ownerId: r.ownerId, sharePercent: parseDecimal(r.share) })),
      })
      toast.success('Composição de proprietários atualizada.')
      onDone()
    } catch (e) {
      if (e instanceof ApiError && e.status === 409) setError('O imóvel foi alterado por outra pessoa. Cancele e abra a edição novamente.')
      else setError(e instanceof ApiError ? e.message : 'Não foi possível salvar a composição.')
    }
  }

  const available = (candidates.data?.items ?? []).filter((c) => !rows.some((r) => r.ownerId === c.id))

  return (
    <section aria-labelledby="owners-editor" className="space-y-4 rounded-lg border p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 id="owners-editor" className="text-sm font-medium">
          Editar composição
        </h3>
        <Button size="sm" variant="ghost" onClick={splitEqually} disabled={rows.length < 2}>
          Dividir igualmente
        </Button>
      </div>

      {error && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{error}</AlertDescription>
        </Alert>
      )}

      {rows.length === 0 ? (
        <p className="text-sm text-muted-foreground">Nenhum proprietário na composição. Busque abaixo para adicionar.</p>
      ) : (
        <ul className="space-y-2">
          {rows.map((r) => {
            const v = parseDecimal(r.share)
            const bad = v !== null && (Number.isNaN(v) || v <= 0 || v > 100)
            return (
              <li key={r.ownerId} className="flex items-center gap-3">
                <div className="min-w-0 flex-1">
                  <div className="truncate text-sm font-medium">{r.ownerName}</div>
                  <div className="text-xs text-muted-foreground">{r.documentMasked}</div>
                </div>
                <div className="flex items-center gap-1">
                  <Input
                    value={r.share}
                    onChange={(e) => setShare(r.ownerId, e.target.value)}
                    inputMode="decimal"
                    placeholder="a definir"
                    aria-label={`Participação de ${r.ownerName} (%)`}
                    aria-invalid={bad || undefined}
                    className="w-28 text-right tabular-nums"
                  />
                  <span className="text-sm text-muted-foreground">%</span>
                </div>
                <Button size="icon" variant="ghost" onClick={() => remove(r.ownerId)} aria-label={`Remover ${r.ownerName}`}>
                  <Trash2 />
                </Button>
              </li>
            )
          })}
        </ul>
      )}

      <div
        className={cn(
          'flex flex-wrap items-center justify-between gap-2 rounded-md px-3 py-2 text-sm',
          summary.complete ? 'bg-success/10 text-success' : summary.sumMismatch || summary.invalid ? 'bg-destructive/10 text-destructive' : 'bg-muted text-muted-foreground',
        )}
        role="status"
      >
        <span>
          Soma informada: <strong className="tabular-nums">{formatPercent(summary.sum)}</strong>
        </span>
        <span>
          {summary.complete
            ? 'Composição completa.'
            : summary.sumMismatch
              ? 'A soma deve ser 100%.'
              : rows.length === 0
                ? 'Sem proprietários.'
                : 'Composição pendente: há participações a definir.'}
        </span>
      </div>

      <div className="space-y-2">
        <SearchInput value={search} onChange={setSearch} placeholder="Buscar proprietário por nome ou documento" label="Buscar proprietário para adicionar" />
        {debounced.length >= 2 &&
          (candidates.isPending ? (
            <LoadingBlock rows={2} />
          ) : candidates.isError ? (
            <p className="text-sm text-destructive">Não foi possível buscar proprietários.</p>
          ) : available.length === 0 ? (
            <p className="text-sm text-muted-foreground">
              Nenhum proprietário encontrado.{' '}
              <Link to="/proprietarios" className="inline-flex items-center gap-1 underline">
                <UserPlus className="size-3.5" /> Cadastrar proprietário
              </Link>
            </p>
          ) : (
            <ul className="divide-y rounded-md border">
              {available.map((c) => (
                <li key={c.id}>
                  <button type="button" onClick={() => add(c)} className="flex w-full items-center justify-between gap-2 px-3 py-2 text-left text-sm hover:bg-muted/60">
                    <span className="min-w-0">
                      <span className="block truncate font-medium">{c.name}</span>
                      <span className="text-xs text-muted-foreground">{c.documentMasked}</span>
                    </span>
                    <Plus className="size-4 text-muted-foreground" aria-hidden="true" />
                  </button>
                </li>
              ))}
            </ul>
          ))}
      </div>

      <div className="flex justify-end gap-2">
        <Button variant="outline" onClick={onDone} disabled={save.isPending}>
          Cancelar
        </Button>
        <Button onClick={() => void onSave()} disabled={save.isPending}>
          {save.isPending && <Loader2 className="animate-spin" />}
          Salvar composição
        </Button>
      </div>
    </section>
  )
}
