import { ExternalLink, X } from 'lucide-react'
import type { ReactNode } from 'react'
import { Link } from 'react-router'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { EmptyState, ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { useAuditEntry, useAuditLog, useAuditOptions } from '@/features/audit/hooks'
import { auditActionLabel, auditEntityLabel, auditEntityRoute, prettyChanges, type AuditListItem, type AuditListParams } from '@/features/audit/schemas'
import { useClampPage, useSearchText, useUrlFilters } from '@/hooks/use-url-filters'
import { formatDateTime } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 25
const ALL = 'all'
const DATE = /^\d{4}-\d{2}-\d{2}$/

/** Trilha de auditoria (audit.read): somente leitura, filtros na URL. */
export function AuditPage() {
  const { searchParams, update } = useUrlFilters()
  const date = (key: string) => (DATE.test(searchParams.get(key) ?? '') ? (searchParams.get(key) as string) : null)
  const params: AuditListParams = {
    from: date('de'),
    to: date('ate'),
    userId: positiveInt(searchParams.get('usuario'), 0) || null,
    entityType: searchParams.get('entidade'),
    entityId: searchParams.get('registro'),
    action: searchParams.get('acao'),
    search: searchParams.get('q') ?? '',
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const [searchText, setSearchText] = useSearchText(params.search, (q) => update({ q }))
  const log = useAuditLog(params)
  const options = useAuditOptions()
  useClampPage(log.data?.totalCount, PAGE_SIZE, params.page, log.isFetching, (page) => update({ page }))
  const selected = positiveInt(searchParams.get('detalhe'), 0) || null

  const hasFilters = Boolean(params.search || params.from || params.to || params.userId || params.entityType || params.entityId || params.action)
  const clear = () => {
    setSearchText('')
    update({ q: null, de: null, ate: null, usuario: null, entidade: null, registro: null, acao: null })
  }

  const columns: Column<AuditListItem>[] = [
    { id: 'when', header: 'Quando', className: 'whitespace-nowrap text-sm', cell: (a) => formatDateTime(a.occurredAt) },
    { id: 'user', header: 'Usuário', className: 'hidden md:table-cell text-sm', cell: (a) => a.userName ?? 'Sistema' },
    {
      id: 'what',
      header: 'Operação',
      cell: (a) => (
        <div className="min-w-0">
          <button type="button" className="text-left font-medium hover:underline" onClick={() => update({ detalhe: a.id, page: params.page })}>
            {auditActionLabel(a.action)} · {auditEntityLabel(a.entityType)}
            {a.entityId ? ` #${a.entityId}` : ''}
          </button>
          {a.summary && <div className="line-clamp-2 text-xs text-muted-foreground">{a.summary}</div>}
          <div className="text-xs text-muted-foreground md:hidden">{a.userName ?? 'Sistema'}</div>
        </div>
      ),
    },
  ]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader title="Auditoria" description="Operações registradas no sistema. Senhas, tokens e dados bancários nunca são gravados." />
      <div className="mb-4 grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Resumo ou usuário" label="Buscar na auditoria" className="lg:col-span-2" />
        <FilterSelect
          label="Usuário"
          value={params.userId ? String(params.userId) : null}
          allLabel="Todos os usuários"
          options={options.data?.users.map((u) => ({ value: String(u.id), label: u.name })) ?? []}
          onChange={(usuario) => update({ usuario })}
        />
        <FilterSelect
          label="Ação"
          value={params.action}
          allLabel="Todas as ações"
          options={options.data?.actions.map((a) => ({ value: a, label: auditActionLabel(a) })) ?? []}
          onChange={(acao) => update({ acao })}
        />
        <FilterSelect
          label="Entidade"
          value={params.entityType}
          allLabel="Todas as entidades"
          options={options.data?.entityTypes.map((e) => ({ value: e, label: auditEntityLabel(e) })) ?? []}
          onChange={(entidade) => update({ entidade, registro: null })}
        />
        <Input
          aria-label="Código do registro"
          placeholder="Nº do registro"
          value={params.entityId ?? ''}
          disabled={!params.entityType}
          onChange={(e) => update({ registro: e.target.value.trim() || null })}
        />
        <div className="flex items-center gap-2">
          <Label htmlFor="audit-from" className="shrink-0 text-xs text-muted-foreground">
            De
          </Label>
          <Input id="audit-from" type="date" value={params.from ?? ''} onChange={(e) => update({ de: e.target.value || null })} />
        </div>
        <div className="flex items-center gap-2">
          <Label htmlFor="audit-to" className="shrink-0 text-xs text-muted-foreground">
            Até
          </Label>
          <Input id="audit-to" type="date" value={params.to ?? ''} onChange={(e) => update({ ate: e.target.value || null })} />
        </div>
      </div>
      {hasFilters && (
        <div className="mb-3">
          <Button variant="outline" size="sm" onClick={clear}>
            <X /> Limpar filtros
          </Button>
        </div>
      )}
      <DataTable
        label="Registros de auditoria"
        columns={columns}
        rows={log.data?.items}
        getRowId={(a) => a.id}
        isPending={log.isPending}
        isFetching={log.isFetching}
        error={log.error}
        onRetry={() => void log.refetch()}
        pagination={log.data && { page: log.data.page, pageSize: log.data.pageSize, totalCount: log.data.totalCount, onPageChange: (page) => update({ page }) }}
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhum registro encontrado"
              description="Ajuste a busca ou os filtros."
              action={
                <Button variant="outline" size="sm" onClick={clear}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState title="Nenhum registro de auditoria" />
          )
        }
      />
      <AuditDetailDialog id={selected} onClose={() => update({ detalhe: null, page: params.page })} />
    </div>
  )
}

function FilterSelect({
  label,
  value,
  allLabel,
  options,
  onChange,
}: {
  label: string
  value: string | null
  allLabel: string
  options: { value: string; label: string }[]
  onChange: (value: string | null) => void
}) {
  return (
    <Select value={value ?? ALL} onValueChange={(v) => onChange(v === ALL ? null : v)}>
      <SelectTrigger className="w-full" aria-label={label}>
        <SelectValue />
      </SelectTrigger>
      <SelectContent>
        <SelectItem value={ALL}>{allLabel}</SelectItem>
        {options.map((o) => (
          <SelectItem key={o.value} value={o.value}>
            {o.label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}

function AuditDetailDialog({ id, onClose }: { id: number | null; onClose: () => void }) {
  const entry = useAuditEntry(id)
  const route = entry.data ? auditEntityRoute(entry.data.entityType, entry.data.entityId) : null
  const changes = prettyChanges(entry.data?.changes ?? null)
  return (
    <Dialog open={id !== null} onOpenChange={(o) => !o && onClose()}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-2xl">
        <DialogHeader>
          <DialogTitle>
            {entry.data ? `${auditActionLabel(entry.data.action)} · ${auditEntityLabel(entry.data.entityType)}${entry.data.entityId ? ` #${entry.data.entityId}` : ''}` : 'Registro de auditoria'}
          </DialogTitle>
          <DialogDescription>{entry.data ? formatDateTime(entry.data.occurredAt) : 'Carregando…'}</DialogDescription>
        </DialogHeader>
        {entry.isPending ? (
          <LoadingBlock rows={4} />
        ) : entry.isError ? (
          <ErrorState error={entry.error} onRetry={() => void entry.refetch()} />
        ) : (
          <div className="space-y-4 text-sm">
            {entry.data.summary && <p>{entry.data.summary}</p>}
            <dl className="grid gap-x-6 gap-y-2 sm:grid-cols-2">
              <Item label="Usuário">{entry.data.userName ?? 'Sistema'}</Item>
              <Item label="Endereço IP">{entry.data.ipAddress ?? '—'}</Item>
              <Item label="Código da ação">
                <code className="text-xs">{entry.data.action}</code>
              </Item>
              <Item label="Correlação">
                <code className="break-all text-xs">{entry.data.correlationId ?? '—'}</code>
              </Item>
            </dl>
            {route && (
              <Button variant="outline" size="sm" asChild>
                <Link to={route}>
                  <ExternalLink /> Abrir registro
                </Link>
              </Button>
            )}
            <div>
              <div className="mb-1.5 text-xs font-medium uppercase tracking-wide text-muted-foreground">Alterações</div>
              {changes ? (
                <pre className="max-h-80 overflow-auto rounded-md border bg-muted/40 p-3 text-xs leading-relaxed">{changes}</pre>
              ) : (
                <p className="text-muted-foreground">Sem detalhes de alteração.</p>
              )}
            </div>
          </div>
        )}
      </DialogContent>
    </Dialog>
  )
}

function Item({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd>{children}</dd>
    </div>
  )
}
