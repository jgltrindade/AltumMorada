import { MoreHorizontal, Paperclip, Pencil, Plus, Trash2, UserPlus } from 'lucide-react'
import { useEffect, useEffectEvent, useState } from 'react'
import { useSearchParams } from 'react-router'
import { toast } from 'sonner'
import { DataTable, type Column } from '@/components/data/DataTable'
import { SearchInput } from '@/components/data/SearchInput'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { EmptyState } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { DocumentsDialog } from '@/features/documents/components/Documents'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { OwnerFormDialog } from '@/features/owners/components/OwnerFormDialog'
import { useDeleteOwner, useOwners } from '@/features/owners/hooks'
import type { OwnerListItem, OwnerListParams } from '@/features/owners/schemas'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatDocument, PERSON_TYPE_LABEL } from '@/lib/brazil'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20

function useOwnerListParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const params: OwnerListParams = { search: searchParams.get('q') ?? '', page: positiveInt(searchParams.get('page'), 1), pageSize: PAGE_SIZE }
  const update = (changes: Partial<{ q: string; page: number }>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        if (changes.q) next.set('q', changes.q)
        else if ('q' in changes) next.delete('q')
        if (changes.page && changes.page > 1) next.set('page', String(changes.page))
        else next.delete('page')
        return next
      },
      { replace: true },
    )
  return { params, update }
}

export function OwnersPage() {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'owners.write')
  const canReadDocuments = hasPermission(me, 'documents.read')
  const canSeeBank = hasPermission(me, 'owners.bank.read')
  const { params, update } = useOwnerListParams()

  const [searchText, setSearchText] = useState(params.search)
  const debouncedSearch = useDebouncedValue(searchText)
  const onSearchSettled = useEffectEvent((text: string) => {
    if (text !== params.search) update({ q: text })
  })
  useEffect(() => onSearchSettled(debouncedSearch), [debouncedSearch])

  const owners = useOwners(params)
  const remove = useDeleteOwner()
  const [formState, setFormState] = useState<{ open: boolean; ownerId: number | null }>({ open: false, ownerId: null })
  const [toDelete, setToDelete] = useState<OwnerListItem | null>(null)
  const [docsOwner, setDocsOwner] = useState<OwnerListItem | null>(null)

  const totalPages = owners.data ? Math.max(1, Math.ceil(owners.data.totalCount / params.pageSize)) : 1
  const pageOutOfRange = !!owners.data && !owners.isFetching && params.page > totalPages
  const goToPage = useEffectEvent((page: number) => update({ page }))
  useEffect(() => {
    if (pageOutOfRange) goToPage(totalPages)
  }, [pageOutOfRange, totalPages])

  const columns: Column<OwnerListItem>[] = [
    {
      id: 'name',
      header: 'Proprietário',
      cell: (o) => (
        <button type="button" className="min-w-0 text-left hover:underline disabled:no-underline" onClick={() => setFormState({ open: true, ownerId: o.id })} disabled={!canWrite}>
          <div className="truncate font-medium">{o.name}</div>
          <div className="truncate text-xs text-muted-foreground">{o.tradeName ?? PERSON_TYPE_LABEL[o.personType]}</div>
        </button>
      ),
    },
    { id: 'doc', header: 'CPF/CNPJ', className: 'hidden md:table-cell font-mono text-xs', cell: (o) => formatDocument(o.documentMasked) },
    {
      id: 'contact',
      header: 'Contato',
      className: 'hidden lg:table-cell',
      cell: (o) => (
        <div className="min-w-0 text-sm">
          <div className="truncate">{o.email ?? '—'}</div>
          {o.phone && <div className="truncate text-xs text-muted-foreground">{o.phone}</div>}
        </div>
      ),
    },
    { id: 'city', header: 'Cidade', className: 'hidden sm:table-cell', cell: (o) => (o.city ? `${o.city}${o.state ? `/${o.state}` : ''}` : '—') },
    {
      id: 'properties',
      header: 'Imóveis',
      cell: (o) => (o.propertyCount > 0 ? <Badge variant="secondary">{o.propertyCount}</Badge> : <span className="text-muted-foreground">0</span>),
    },
  ]
  if (canWrite || canReadDocuments) {
    columns.push({
      id: 'actions',
      header: <span className="sr-only">Ações</span>,
      className: 'w-12 text-right',
      cell: (o) => (
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="ghost" size="icon-sm" aria-label={`Ações para ${o.name}`}>
              <MoreHorizontal />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="w-44">
            {canWrite && (
              <DropdownMenuItem onSelect={() => setFormState({ open: true, ownerId: o.id })}>
                <Pencil /> Editar
              </DropdownMenuItem>
            )}
            {canReadDocuments && (
              <DropdownMenuItem onSelect={() => setDocsOwner(o)}>
                <Paperclip /> Documentos
              </DropdownMenuItem>
            )}
            {canWrite && (
              <>
                <DropdownMenuSeparator />
                <DropdownMenuItem variant="destructive" onSelect={() => setToDelete(o)}>
                  <Trash2 /> Excluir
                </DropdownMenuItem>
              </>
            )}
          </DropdownMenuContent>
        </DropdownMenu>
      ),
    })
  }

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Proprietários"
        description="Pessoas e empresas donas dos imóveis administrados."
        actions={
          canWrite && (
            <Button onClick={() => setFormState({ open: true, ownerId: null })}>
              <Plus /> Novo proprietário
            </Button>
          )
        }
      />
      <div className="mb-4">
        <SearchInput value={searchText} onChange={setSearchText} placeholder="Buscar por nome, e-mail ou CPF/CNPJ" label="Buscar proprietários" className="sm:max-w-sm" />
      </div>
      <DataTable
        label="Proprietários"
        columns={columns}
        rows={owners.data?.items}
        getRowId={(o) => o.id}
        isPending={owners.isPending}
        isFetching={owners.isFetching}
        error={owners.error}
        onRetry={() => void owners.refetch()}
        pagination={owners.data && { page: owners.data.page, pageSize: owners.data.pageSize, totalCount: owners.data.totalCount, onPageChange: (page) => update({ page }) }}
        empty={
          params.search ? (
            <EmptyState
              title="Nenhum proprietário encontrado"
              description="Ajuste a busca."
              action={
                <Button variant="outline" size="sm" onClick={() => { setSearchText(''); update({ q: '' }) }}>
                  Limpar busca
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhum proprietário cadastrado"
              description={canWrite ? undefined : 'Aparecem aqui os proprietários dos imóveis atribuídos a você.'}
              action={
                canWrite && (
                  <Button size="sm" onClick={() => setFormState({ open: true, ownerId: null })}>
                    <UserPlus /> Cadastrar proprietário
                  </Button>
                )
              }
            />
          )
        }
      />

      {canWrite && (
        <OwnerFormDialog
          open={formState.open}
          onOpenChange={(open) => setFormState((s) => ({ ...s, open }))}
          ownerId={formState.ownerId}
          canSeeBank={canSeeBank}
          onSaved={(owner, created) => {
            setFormState((s) => ({ ...s, open: false }))
            toast.success(created ? `${owner.name} cadastrado.` : `Dados de ${owner.name} atualizados.`)
          }}
        />
      )}

      {docsOwner && (
        <DocumentsDialog
          target="Proprietario"
          targetId={docsOwner.id}
          defaultCategory="Identificacao"
          title={`Documentos · ${docsOwner.name}`}
          open
          onOpenChange={(open) => !open && setDocsOwner(null)}
        />
      )}

      <ConfirmDialog
        open={toDelete !== null}
        onOpenChange={(open) => !open && setToDelete(null)}
        title={`Excluir ${toDelete?.name ?? ''}?`}
        description="O cadastro deixa de aparecer nas listas, mas o histórico é preservado. Não é possível excluir proprietários com imóveis vinculados."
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
