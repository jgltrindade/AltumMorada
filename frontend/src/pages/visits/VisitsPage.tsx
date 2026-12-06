import { CalendarPlus } from 'lucide-react'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { VisitFormDialog } from '@/features/commercial/components/VisitFormDialog'
import { VisitList } from '@/features/commercial/components/VisitList'
import { useVisits } from '@/features/commercial/hooks'
import { addDays, localDateTimeToUtc, todaySaoPaulo, VISIT_STATUS_LABEL, VISIT_STATUSES, visitStatusSchema, type VisitListParams } from '@/features/commercial/schemas'
import { useBrokers } from '@/features/properties/hooks'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 25
const ALL = 'all'
const DATE = /^\d{4}-\d{2}-\d{2}$/

/** Agenda de visitas por período (datas civis de Brasília convertidas para o intervalo UTC). */
export function VisitsPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'visits.write')
  const seesAll = hasPermission(me, 'records.all')
  const brokers = useBrokers(seesAll)
  const [creating, setCreating] = useState(false)
  const [searchParams, setSearchParams] = useSearchParams()

  const today = todaySaoPaulo()
  const fromParam = searchParams.get('de')
  const toParam = searchParams.get('ate')
  const fromDate = fromParam === '' ? '' : fromParam && DATE.test(fromParam) ? fromParam : today
  const toDate = toParam && DATE.test(toParam) ? toParam : ''
  const status = visitStatusSchema.safeParse(searchParams.get('situacao'))
  const brokerId = positiveInt(searchParams.get('corretor'), 0) || null

  const params: VisitListParams = {
    from: fromDate ? localDateTimeToUtc(`${fromDate}T00:00`) : null,
    to: toDate ? localDateTimeToUtc(`${addDays(toDate, 1)}T00:00`) : null,
    status: status.success ? status.data : null,
    brokerId,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const visits = useVisits(params)

  const update = (changes: Record<string, string | null>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        for (const [key, value] of Object.entries(changes)) {
          if (value === null) next.delete(key)
          else next.set(key, value)
        }
        if (!('page' in changes)) next.delete('page')
        return next
      },
      { replace: true },
    )

  const totalPages = visits.data ? Math.max(1, Math.ceil(visits.data.totalCount / visits.data.pageSize)) : 1
  const filtered = fromDate !== today || toDate !== '' || params.status !== null || brokerId !== null

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Visitas"
        description="Agenda de visitas aos imóveis, no horário de Brasília."
        actions={
          canWrite && (
            <Button onClick={() => setCreating(true)}>
              <CalendarPlus /> Agendar visita
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-wrap items-end gap-3">
        <div className="space-y-1">
          <Label htmlFor="visits-from">De</Label>
          <Input id="visits-from" type="date" className="w-40" value={fromDate} onChange={(e) => update({ de: e.target.value })} />
        </div>
        <div className="space-y-1">
          <Label htmlFor="visits-to">Até</Label>
          <Input id="visits-to" type="date" className="w-40" min={fromDate || undefined} value={toDate} onChange={(e) => update({ ate: e.target.value || null })} />
        </div>
        <Select value={params.status ?? ALL} onValueChange={(v) => update({ situacao: v === ALL ? null : v })}>
          <SelectTrigger className="w-full sm:w-44" aria-label="Filtrar por situação">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas as situações</SelectItem>
            {VISIT_STATUSES.map((s) => (
              <SelectItem key={s} value={s}>
                {VISIT_STATUS_LABEL[s]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        {seesAll && (
          <Select value={brokerId ? String(brokerId) : ALL} onValueChange={(v) => update({ corretor: v === ALL ? null : v })} disabled={brokers.isPending}>
            <SelectTrigger className="w-full sm:w-52" aria-label="Filtrar por corretor">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Todos os corretores</SelectItem>
              {(brokers.data ?? []).map((b) => (
                <SelectItem key={b.id} value={String(b.id)}>
                  {b.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        )}
        {filtered && (
          <Button variant="ghost" size="sm" onClick={() => update({ de: null, ate: null, situacao: null, corretor: null })}>
            Limpar filtros
          </Button>
        )}
      </div>

      {visits.isPending ? (
        <LoadingBlock rows={5} />
      ) : visits.error ? (
        <ErrorState error={visits.error} onRetry={() => void visits.refetch()} />
      ) : visits.data.items.length === 0 ? (
        <EmptyState
          title={filtered ? 'Nenhuma visita no período' : 'Nenhuma visita agendada'}
          description={filtered ? 'Ajuste o período ou os filtros.' : 'As próximas visitas aparecem aqui.'}
          action={
            canWrite && (
              <Button size="sm" onClick={() => setCreating(true)}>
                <CalendarPlus /> Agendar visita
              </Button>
            )
          }
        />
      ) : (
        <div className={visits.isFetching ? 'opacity-70 transition-opacity' : undefined}>
          <VisitList visits={visits.data.items} canWrite={canWrite} seesAll={seesAll} />
          {totalPages > 1 && (
            <div className="mt-3 flex items-center justify-end gap-2 text-sm">
              <span className="text-muted-foreground">
                Página {visits.data.page} de {totalPages} · {visits.data.totalCount} visitas
              </span>
              <Button variant="outline" size="sm" disabled={visits.data.page <= 1} onClick={() => update({ page: String(visits.data.page - 1) })}>
                Anterior
              </Button>
              <Button variant="outline" size="sm" disabled={visits.data.page >= totalPages} onClick={() => update({ page: String(visits.data.page + 1) })}>
                Próxima
              </Button>
            </div>
          )}
        </div>
      )}
      {creating && <VisitFormDialog seesAll={seesAll} onClose={() => setCreating(false)} />}
    </div>
  )
}
