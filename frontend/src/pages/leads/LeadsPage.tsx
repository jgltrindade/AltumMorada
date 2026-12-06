import { Columns3, Inbox, List, Loader2, MoreHorizontal, Plus, Shuffle, UserPlus } from 'lucide-react'
import { useEffect, useEffectEvent, useState, type DragEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { LeadStageBadge } from '@/features/commercial/components/badges'
import { LeadFormDialog } from '@/features/commercial/components/LeadFormDialog'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { useChangeLeadStage, useDistributePending, useLeadBoard, useLeads } from '@/features/commercial/hooks'
import {
  ASSIGNMENT_MODE_LABEL,
  isClosedStage,
  LEAD_SOURCE_LABEL,
  LEAD_SOURCES,
  LEAD_STAGE_LABEL,
  LEAD_STAGES,
  leadSourceSchema,
  leadStageSchema,
  type LeadListItem,
  type LeadListParams,
  type LeadSource,
  type LeadStage,
} from '@/features/commercial/schemas'
import { useBrokers } from '@/features/properties/hooks'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { errorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'
import { positiveInt } from '@/lib/paging'
import { cn } from '@/lib/utils'

const PAGE_SIZE = 20
const ALL = 'all'
type View = 'quadro' | 'lista'

function useLeadParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const stage = leadStageSchema.safeParse(searchParams.get('etapa'))
  const source = leadSourceSchema.safeParse(searchParams.get('origem'))
  const broker = positiveInt(searchParams.get('corretor'), 0)
  const view: View = searchParams.get('vista') === 'lista' ? 'lista' : 'quadro'
  const params: LeadListParams = {
    search: searchParams.get('q') ?? '',
    stage: stage.success ? stage.data : null,
    source: source.success ? source.data : null,
    brokerId: broker > 0 ? broker : null,
    unassigned: searchParams.get('pendentes') === '1',
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const update = (changes: Partial<{ q: string; stage: LeadStage | null; source: LeadSource | null; brokerId: number | null; unassigned: boolean; page: number; view: View }>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        const set = (key: string, value: string | null | undefined) => (value ? next.set(key, value) : next.delete(key))
        if ('q' in changes) set('q', changes.q)
        if ('stage' in changes) set('etapa', changes.stage)
        if ('source' in changes) set('origem', changes.source)
        if ('brokerId' in changes) set('corretor', changes.brokerId ? String(changes.brokerId) : null)
        if ('unassigned' in changes) set('pendentes', changes.unassigned ? '1' : null)
        if ('view' in changes) set('vista', changes.view === 'lista' ? 'lista' : null)
        set('page', changes.page && changes.page > 1 ? String(changes.page) : null)
        return next
      },
      { replace: true },
    )
  return { params, view, update }
}

export function LeadsPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'leads.write')
  const canAssign = hasPermission(me, 'leads.assign')
  const seesAll = hasPermission(me, 'records.all')
  const navigate = useNavigate()
  const { params, view, update } = useLeadParams()

  const [searchText, setSearchText] = useState(params.search)
  const debouncedSearch = useDebouncedValue(searchText)
  const onSearchSettled = useEffectEvent((text: string) => {
    if (text !== params.search) update({ q: text })
  })
  useEffect(() => onSearchSettled(debouncedSearch), [debouncedSearch])

  const brokers = useBrokers(seesAll)
  const distribute = useDistributePending()
  const [creating, setCreating] = useState(false)

  const hasFilters = params.search !== '' || params.stage !== null || params.source !== null || params.brokerId !== null || params.unassigned
  const clearFilters = () => {
    setSearchText('')
    update({ q: '', stage: null, source: null, brokerId: null, unassigned: false })
  }

  const runDistribution = async () => {
    try {
      const r = await distribute.mutateAsync()
      if (r.distributed > 0) toast.success(`${r.distributed} lead(s) distribuído(s).${r.pending ? ` ${r.pending} ainda aguardando.` : ''}`)
      else if (r.availableBrokers === 0) toast.info('Nenhum corretor com presença confirmada. Os leads seguem aguardando distribuição.')
      else toast.info('Não há leads aguardando distribuição.')
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Leads"
        description="Funil comercial: do primeiro contato ao fechamento."
        actions={
          <>
            {canAssign && (
              <Button variant="outline" onClick={() => void runDistribution()} disabled={distribute.isPending}>
                {distribute.isPending ? <Loader2 className="animate-spin" /> : <Shuffle />} Distribuir pendentes
              </Button>
            )}
            {canWrite && (
              <Button onClick={() => setCreating(true)}>
                <Plus /> Novo lead
              </Button>
            )}
          </>
        }
      />

      <div className="mb-4 flex flex-col gap-3 lg:flex-row lg:items-center">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Buscar por nome, e-mail ou telefone" label="Buscar leads" className="lg:w-72 lg:shrink-0" />
        <div className="flex flex-wrap items-center gap-2">
          <Select value={params.source ?? ALL} onValueChange={(v) => update({ source: v === ALL ? null : (v as LeadSource) })}>
            <SelectTrigger className="w-40" aria-label="Filtrar por origem">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Todas as origens</SelectItem>
              {LEAD_SOURCES.map((s) => (
                <SelectItem key={s} value={s}>
                  {LEAD_SOURCE_LABEL[s]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          {view === 'lista' && (
            <Select value={params.stage ?? ALL} onValueChange={(v) => update({ stage: v === ALL ? null : (v as LeadStage) })}>
              <SelectTrigger className="w-40" aria-label="Filtrar por etapa">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value={ALL}>Todas as etapas</SelectItem>
                {LEAD_STAGES.map((s) => (
                  <SelectItem key={s} value={s}>
                    {LEAD_STAGE_LABEL[s]}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          )}
          {seesAll && (
            <Select
              value={params.brokerId ? String(params.brokerId) : ALL}
              onValueChange={(v) => update({ brokerId: v === ALL ? null : Number(v), unassigned: false })}
              disabled={brokers.isPending}
            >
              <SelectTrigger className="w-44" aria-label="Filtrar por corretor">
                <SelectValue placeholder="Corretor" />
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
          {seesAll && (
            <Button
              variant={params.unassigned ? 'default' : 'outline'}
              size="sm"
              aria-pressed={params.unassigned}
              onClick={() => update({ unassigned: !params.unassigned, brokerId: null })}
            >
              <Inbox /> Aguardando distribuição
            </Button>
          )}
          {hasFilters && (
            <Button variant="ghost" size="sm" onClick={clearFilters}>
              Limpar filtros
            </Button>
          )}
        </div>
        <div className="flex gap-1 rounded-lg border p-1 lg:ml-auto" role="group" aria-label="Modo de exibição">
          <Button size="sm" variant={view === 'quadro' ? 'secondary' : 'ghost'} aria-pressed={view === 'quadro'} onClick={() => update({ view: 'quadro' })}>
            <Columns3 /> Quadro
          </Button>
          <Button size="sm" variant={view === 'lista' ? 'secondary' : 'ghost'} aria-pressed={view === 'lista'} onClick={() => update({ view: 'lista' })}>
            <List /> Lista
          </Button>
        </div>
      </div>

      {view === 'quadro' ? (
        <LeadKanban params={params} canWrite={canWrite} canReopen={canAssign} hasFilters={hasFilters} onClear={clearFilters} onCreate={canWrite ? () => setCreating(true) : undefined} />
      ) : (
        <LeadTable params={params} update={update} hasFilters={hasFilters} onClear={clearFilters} onCreate={canWrite ? () => setCreating(true) : undefined} />
      )}

      {creating && <LeadFormDialog lead={null} canAssign={canAssign} onClose={() => setCreating(false)} onSaved={(l) => void navigate(`/leads/${l.id}`)} />}
    </div>
  )
}

function LeadTable({
  params,
  update,
  hasFilters,
  onClear,
  onCreate,
}: {
  params: LeadListParams
  update: (c: { page: number }) => void
  hasFilters: boolean
  onClear: () => void
  onCreate?: () => void
}) {
  const leads = useLeads(params)
  const totalPages = leads.data ? Math.max(1, Math.ceil(leads.data.totalCount / params.pageSize)) : 1
  const pageOutOfRange = !!leads.data && !leads.isFetching && params.page > totalPages
  const goToPage = useEffectEvent((page: number) => update({ page }))
  useEffect(() => {
    if (pageOutOfRange) goToPage(totalPages)
  }, [pageOutOfRange, totalPages])

  const columns: Column<LeadListItem>[] = [
    {
      id: 'name',
      header: 'Lead',
      cell: (l) => (
        <div className="min-w-0">
          <Link to={`/leads/${l.id}`} className="block truncate font-medium hover:underline">
            {l.name}
          </Link>
          <div className="truncate text-xs text-muted-foreground">{l.phone ?? l.email ?? '—'}</div>
        </div>
      ),
    },
    { id: 'stage', header: 'Etapa', cell: (l) => <LeadStageBadge stage={l.stage} /> },
    { id: 'source', header: 'Origem', className: 'hidden md:table-cell', cell: (l) => LEAD_SOURCE_LABEL[l.source] },
    {
      id: 'broker',
      header: 'Responsável',
      className: 'hidden sm:table-cell',
      cell: (l) =>
        l.assignedBrokerName ? (
          <span>
            {l.assignedBrokerName}
            {l.assignmentMode && <span className="text-xs text-muted-foreground"> · {ASSIGNMENT_MODE_LABEL[l.assignmentMode]}</span>}
          </span>
        ) : (
          <Badge variant="outline" className="border-warning text-foreground">
            Aguardando distribuição
          </Badge>
        ),
    },
    { id: 'created', header: 'Cadastro', className: 'hidden lg:table-cell text-muted-foreground', cell: (l) => formatDateTime(l.createdAt) },
  ]

  return (
    <DataTable
      label="Leads"
      columns={columns}
      rows={leads.data?.items}
      getRowId={(l) => l.id}
      isPending={leads.isPending}
      isFetching={leads.isFetching}
      error={leads.error}
      onRetry={() => void leads.refetch()}
      pagination={leads.data && { page: leads.data.page, pageSize: leads.data.pageSize, totalCount: leads.data.totalCount, onPageChange: (page) => update({ page }) }}
      empty={
        hasFilters ? (
          <EmptyState
            title="Nenhum lead encontrado"
            description="Ajuste a busca ou os filtros."
            action={
              <Button variant="outline" size="sm" onClick={onClear}>
                Limpar filtros
              </Button>
            }
          />
        ) : (
          <EmptyState
            title="Nenhum lead ainda"
            description="Cadastre o primeiro contato recebido."
            action={
              onCreate && (
                <Button size="sm" onClick={onCreate}>
                  <UserPlus /> Cadastrar lead
                </Button>
              )
            }
          />
        )
      }
      skeletonRows={8}
    />
  )
}

/** Quadro Kanban por etapa: arrastar e soltar (mouse) ou menu "Mover para" (teclado/toque). */
function LeadKanban({
  params,
  canWrite,
  canReopen,
  hasFilters,
  onClear,
  onCreate,
}: {
  params: LeadListParams
  canWrite: boolean
  canReopen: boolean
  hasFilters: boolean
  onClear: () => void
  onCreate?: () => void
}) {
  const board = useLeadBoard({ search: params.search, source: params.source, brokerId: params.brokerId, unassigned: params.unassigned })
  const change = useChangeLeadStage()
  const [dragging, setDragging] = useState<LeadListItem | null>(null)
  const [over, setOver] = useState<LeadStage | null>(null)
  const [losing, setLosing] = useState<LeadListItem | null>(null)

  const canMove = (lead: LeadListItem, to: LeadStage) => canWrite && lead.stage !== to && (!isClosedStage(lead.stage) || canReopen)

  const move = async (lead: LeadListItem, to: LeadStage) => {
    if (to === 'Perdido') {
      setLosing(lead)
      return
    }
    try {
      await change.mutateAsync({ id: lead.id, stage: to, lostReason: null, version: lead.version })
      toast.success(`${lead.name}: ${LEAD_STAGE_LABEL[to]}.`)
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  if (board.isPending) return <LoadingBlock rows={4} />
  if (board.error && !board.data) return <ErrorState error={board.error} onRetry={() => void board.refetch()} />
  const columns = board.data?.columns ?? []
  const total = columns.reduce((sum, c) => sum + c.count, 0)
  if (total === 0)
    return hasFilters ? (
      <EmptyState
        title="Nenhum lead encontrado"
        description="Ajuste a busca ou os filtros."
        action={
          <Button variant="outline" size="sm" onClick={onClear}>
            Limpar filtros
          </Button>
        }
      />
    ) : (
      <EmptyState
        title="Nenhum lead ainda"
        description="Cadastre o primeiro contato recebido."
        action={
          onCreate && (
            <Button size="sm" onClick={onCreate}>
              <UserPlus /> Cadastrar lead
            </Button>
          )
        }
      />
    )

  const onDrop = (e: DragEvent, stage: LeadStage) => {
    e.preventDefault()
    setOver(null)
    const lead = dragging
    setDragging(null)
    if (lead && canMove(lead, stage)) void move(lead, stage)
  }

  return (
    <>
      <div className={cn('flex gap-3 overflow-x-auto pb-3 transition-opacity', board.isFetching && 'opacity-70')} aria-busy={board.isFetching}>
        {columns.map((col) => (
          <section
            key={col.stage}
            aria-label={`${LEAD_STAGE_LABEL[col.stage]}: ${col.count} lead(s)`}
            className={cn(
              'flex w-72 shrink-0 flex-col rounded-lg border bg-muted/30',
              over === col.stage && dragging && canMove(dragging, col.stage) && 'border-primary bg-primary/5',
            )}
            onDragOver={(e) => {
              if (dragging && canMove(dragging, col.stage)) {
                e.preventDefault()
                setOver(col.stage)
              }
            }}
            onDragLeave={() => setOver((s) => (s === col.stage ? null : s))}
            onDrop={(e) => onDrop(e, col.stage)}
          >
            <header className="flex items-center justify-between border-b px-3 py-2">
              <LeadStageBadge stage={col.stage} />
              <span className="text-xs text-muted-foreground tabular-nums">{col.count}</span>
            </header>
            <ul className="flex min-h-24 flex-col gap-2 p-2">
              {col.items.map((lead) => (
                <li
                  key={lead.id}
                  draggable={canWrite}
                  onDragStart={(e) => {
                    e.dataTransfer.effectAllowed = 'move'
                    e.dataTransfer.setData('text/plain', String(lead.id))
                    setDragging(lead)
                  }}
                  onDragEnd={() => {
                    setDragging(null)
                    setOver(null)
                  }}
                  className={cn('rounded-md border bg-card p-3 shadow-xs', canWrite && 'cursor-grab active:cursor-grabbing', dragging?.id === lead.id && 'opacity-50')}
                >
                  <div className="flex items-start justify-between gap-2">
                    <Link to={`/leads/${lead.id}`} className="min-w-0 truncate text-sm font-medium hover:underline">
                      {lead.name}
                    </Link>
                    {canWrite && (
                      <DropdownMenu>
                        <DropdownMenuTrigger asChild>
                          <Button variant="ghost" size="icon-sm" className="-mt-1 -mr-1 shrink-0" aria-label={`Mover ${lead.name}`}>
                            <MoreHorizontal />
                          </Button>
                        </DropdownMenuTrigger>
                        <DropdownMenuContent align="end" className="w-48">
                          <DropdownMenuLabel>Mover para</DropdownMenuLabel>
                          {LEAD_STAGES.filter((s) => s !== lead.stage).map((s) => (
                            <DropdownMenuItem key={s} disabled={!canMove(lead, s)} variant={s === 'Perdido' ? 'destructive' : 'default'} onSelect={() => void move(lead, s)}>
                              {LEAD_STAGE_LABEL[s]}
                            </DropdownMenuItem>
                          ))}
                        </DropdownMenuContent>
                      </DropdownMenu>
                    )}
                  </div>
                  <div className="mt-1 truncate text-xs text-muted-foreground">{lead.phone ?? lead.email ?? '—'}</div>
                  <div className="mt-2 flex flex-wrap items-center gap-1 text-xs">
                    <Badge variant="outline">{LEAD_SOURCE_LABEL[lead.source]}</Badge>
                    {lead.propertyCode && <Badge variant="outline">{lead.propertyCode}</Badge>}
                    {lead.assignedBrokerName ? (
                      <span className="truncate text-muted-foreground">{lead.assignedBrokerName}</span>
                    ) : (
                      <Badge variant="outline" className="border-warning">
                        Aguardando
                      </Badge>
                    )}
                  </div>
                </li>
              ))}
              {col.count > col.items.length && (
                <li className="px-1 text-xs text-muted-foreground">
                  + {col.count - col.items.length} lead(s) nesta etapa —{' '}
                  <Link to={`/leads?vista=lista&etapa=${col.stage}`} className="underline">
                    ver na lista
                  </Link>
                </li>
              )}
            </ul>
          </section>
        ))}
      </div>
      <ReasonDialog
        open={losing !== null}
        onOpenChange={(o) => !o && setLosing(null)}
        title={`Marcar ${losing?.name ?? ''} como perdido?`}
        label="Motivo da perda"
        required
        confirmLabel="Marcar como perdido"
        destructive
        onConfirm={async (reason) => {
          if (!losing) return
          await change.mutateAsync({ id: losing.id, stage: 'Perdido', lostReason: reason, version: losing.version })
          toast.success(`${losing.name}: perdido.`)
        }}
      />
    </>
  )
}
