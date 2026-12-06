import { MoreHorizontal, Pencil, Plus, Trash2, UserPlus } from 'lucide-react'
import { useEffect, useEffectEvent, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useClients, useDeleteClient } from '@/features/clients/hooks'
import { CLIENT_ROLES, type ClientListItem, type ClientListParams, type ClientRoleFilter } from '@/features/clients/schemas'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatDocument } from '@/lib/brazil'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'

function useClientListParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const role = searchParams.get('papel')
  const params: ClientListParams = {
    search: searchParams.get('q') ?? '',
    role: CLIENT_ROLES.some((r) => r.filter === role) ? (role as ClientRoleFilter) : null,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const update = (changes: Partial<{ q: string; role: ClientRoleFilter | null; page: number }>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        const set = (key: string, value: string | null | undefined) => (value ? next.set(key, value) : next.delete(key))
        if ('q' in changes) set('q', changes.q)
        if ('role' in changes) set('papel', changes.role)
        set('page', changes.page && changes.page > 1 ? String(changes.page) : null)
        return next
      },
      { replace: true },
    )
  return { params, update }
}

export function ClientsPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'clients.write')
  const navigate = useNavigate()
  const { params, update } = useClientListParams()

  const [searchText, setSearchText] = useState(params.search)
  const debouncedSearch = useDebouncedValue(searchText)
  const onSearchSettled = useEffectEvent((text: string) => {
    if (text !== params.search) update({ q: text })
  })
  useEffect(() => onSearchSettled(debouncedSearch), [debouncedSearch])

  const clients = useClients(params)
  const remove = useDeleteClient()
  const [toDelete, setToDelete] = useState<ClientListItem | null>(null)

  const totalPages = clients.data ? Math.max(1, Math.ceil(clients.data.totalCount / params.pageSize)) : 1
  const pageOutOfRange = !!clients.data && !clients.isFetching && params.page > totalPages
  const goToPage = useEffectEvent((page: number) => update({ page }))
  useEffect(() => {
    if (pageOutOfRange) goToPage(totalPages)
  }, [pageOutOfRange, totalPages])

  const hasFilters = params.search !== '' || params.role !== null
  const clearFilters = () => {
    setSearchText('')
    update({ q: '', role: null })
  }

  const columns: Column<ClientListItem>[] = [
    {
      id: 'name',
      header: 'Cliente',
      cell: (c) => (
        <div className="min-w-0">
          {canWrite ? (
            <Link to={`/clientes/${c.id}`} className="block truncate font-medium hover:underline">
              {c.name}
            </Link>
          ) : (
            <div className="truncate font-medium">{c.name}</div>
          )}
          <div className="truncate text-xs text-muted-foreground">{c.email ?? c.phone ?? 'Sem contato'}</div>
        </div>
      ),
    },
    { id: 'doc', header: 'CPF/CNPJ', className: 'hidden md:table-cell font-mono text-xs', cell: (c) => formatDocument(c.documentMasked) },
    {
      id: 'roles',
      header: 'Papéis',
      className: 'hidden sm:table-cell',
      cell: (c) => {
        const roles = CLIENT_ROLES.filter((r) => c[r.key])
        return roles.length ? (
          <div className="flex flex-wrap gap-1">
            {roles.map((r) => (
              <Badge key={r.key} variant="outline">
                {r.label}
              </Badge>
            ))}
          </div>
        ) : (
          <span className="text-muted-foreground">—</span>
        )
      },
    },
    { id: 'city', header: 'Cidade', className: 'hidden lg:table-cell', cell: (c) => c.city ?? '—' },
    {
      id: 'interests',
      header: 'Interesses',
      className: 'hidden lg:table-cell',
      cell: (c) =>
        c.activeInterests > 0 ? <Badge variant="secondary">{c.activeInterests} ativo(s)</Badge> : <span className="text-muted-foreground">—</span>,
    },
  ]
  if (canWrite) {
    columns.push({
      id: 'actions',
      header: <span className="sr-only">Ações</span>,
      className: 'w-12 text-right',
      cell: (c) => (
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="ghost" size="icon-sm" aria-label={`Ações para ${c.name}`}>
              <MoreHorizontal />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="w-44">
            <DropdownMenuItem onSelect={() => void navigate(`/clientes/${c.id}`)}>
              <Pencil /> Editar
            </DropdownMenuItem>
            <DropdownMenuSeparator />
            <DropdownMenuItem variant="destructive" onSelect={() => setToDelete(c)}>
              <Trash2 /> Excluir
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      ),
    })
  }

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Clientes"
        description="Compradores, locatários, fiadores e investidores."
        actions={
          canWrite && (
            <Button asChild>
              <Link to="/clientes/novo">
                <Plus /> Novo cliente
              </Link>
            </Button>
          )
        }
      />
      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <SearchInput
          value={searchText}
          onChange={setSearchText}
          placeholder="Buscar por nome, documento, e-mail ou telefone"
          label="Buscar clientes"
          className="sm:max-w-sm sm:flex-1"
        />
        <Select value={params.role ?? ALL} onValueChange={(v) => update({ role: v === ALL ? null : (v as ClientRoleFilter) })}>
          <SelectTrigger className="w-full sm:w-44" aria-label="Filtrar por papel">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todos os papéis</SelectItem>
            {CLIENT_ROLES.map((r) => (
              <SelectItem key={r.filter} value={r.filter}>
                {r.label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      <DataTable
        label="Clientes"
        columns={columns}
        rows={clients.data?.items}
        getRowId={(c) => c.id}
        isPending={clients.isPending}
        isFetching={clients.isFetching}
        error={clients.error}
        onRetry={() => void clients.refetch()}
        pagination={
          clients.data && {
            page: clients.data.page,
            pageSize: clients.data.pageSize,
            totalCount: clients.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhum cliente encontrado"
              description="Ajuste a busca ou o filtro."
              action={
                <Button variant="outline" size="sm" onClick={clearFilters}>
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhum cliente cadastrado"
              action={
                canWrite && (
                  <Button size="sm" asChild>
                    <Link to="/clientes/novo">
                      <UserPlus /> Cadastrar cliente
                    </Link>
                  </Button>
                )
              }
            />
          )
        }
      />
      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title={`Excluir ${toDelete?.name ?? ''}?`}
        description="O cliente deixa de aparecer nas listas; o histórico é preservado."
        confirmLabel="Excluir"
        destructive
        onConfirm={async () => {
          if (!toDelete) return
          await remove.mutateAsync(toDelete.id)
          toast.success(`${toDelete.name} excluído.`)
        }}
      />
    </div>
  )
}
