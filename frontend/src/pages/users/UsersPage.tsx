import { KeyRound, MonitorSmartphone, MoreHorizontal, Pencil, Plus, Power, PowerOff, UserPlus } from 'lucide-react'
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
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { useRoles } from '@/features/roles/hooks'
import { TemporaryPasswordDialog } from '@/features/users/components/TemporaryPasswordDialog'
import { UserFormDialog } from '@/features/users/components/UserFormDialog'
import { UserSessionsDialog } from '@/features/users/components/UserSessionsDialog'
import { useResetUserPassword, useSetUserActive, useUsers } from '@/features/users/hooks'
import type { UserListItem, UserListParams, UserStatusFilter } from '@/features/users/schemas'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatDateTime } from '@/lib/format'
import { positiveInt } from '@/lib/paging'

const PAGE_SIZE = 20
const ALL = 'all'

type PendingConfirm = { kind: 'deactivate' | 'activate' | 'reset'; user: UserListItem }
type TemporaryPassword = { title: string; userName: string; email: string; password: string }

/** Filtros e página ficam na URL: recarregar ou compartilhar o link mantém a mesma visão. */
function useUserListParams() {
  const [searchParams, setSearchParams] = useSearchParams()
  const status = searchParams.get('status')
  const params: UserListParams = {
    search: searchParams.get('q') ?? '',
    status: status === 'active' || status === 'inactive' ? status : 'all',
    roleId: searchParams.has('role') ? positiveInt(searchParams.get('role'), 0) || null : null,
    page: positiveInt(searchParams.get('page'), 1),
    pageSize: PAGE_SIZE,
  }
  const update = (changes: Partial<{ q: string; status: UserStatusFilter; role: number | null; page: number }>) =>
    setSearchParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        const set = (key: string, value: string | null) => (value ? next.set(key, value) : next.delete(key))
        if ('q' in changes) set('q', changes.q ?? null)
        if ('status' in changes) set('status', changes.status === 'all' ? null : (changes.status ?? null))
        if ('role' in changes) set('role', changes.role ? String(changes.role) : null)
        // Qualquer mudança de filtro volta para a primeira página.
        set('page', changes.page && changes.page > 1 ? String(changes.page) : null)
        return next
      },
      { replace: true },
    )
  return { params, update }
}

export function UsersPage() {
  const { data: me } = useSession()
  const canManage = hasPermission(me, 'users.manage')
  const { params, update } = useUserListParams()

  // Busca digitada: atualiza a URL com atraso para não consultar a cada tecla.
  const [searchText, setSearchText] = useState(params.search)
  const debouncedSearch = useDebouncedValue(searchText)
  const onSearchSettled = useEffectEvent((text: string) => {
    if (text !== params.search) update({ q: text })
  })
  useEffect(() => onSearchSettled(debouncedSearch), [debouncedSearch])

  const users = useUsers(params)
  const roles = useRoles()

  const [formState, setFormState] = useState<{ open: boolean; userId: number | null }>({ open: false, userId: null })
  const [confirm, setConfirm] = useState<PendingConfirm | null>(null)
  const [tempPassword, setTempPassword] = useState<TemporaryPassword | null>(null)
  const [sessionsUser, setSessionsUser] = useState<{ id: number; name: string } | null>(null)

  const setActive = useSetUserActive()
  const resetPassword = useResetUserPassword()

  // Página além do fim (ex.: após filtrar ou desativar o último item): volta para a última existente.
  const totalPages = users.data ? Math.max(1, Math.ceil(users.data.totalCount / params.pageSize)) : 1
  const pageOutOfRange = !!users.data && !users.isFetching && params.page > totalPages
  const goToPage = useEffectEvent((page: number) => update({ page }))
  useEffect(() => {
    if (pageOutOfRange) goToPage(totalPages)
  }, [pageOutOfRange, totalPages])

  const hasFilters = params.search !== '' || params.status !== 'all' || params.roleId !== null

  const runConfirm = async () => {
    if (!confirm) return
    const { kind, user } = confirm
    if (kind === 'reset') {
      const result = await resetPassword.mutateAsync(user.id)
      setTempPassword({ title: 'Senha redefinida', userName: result.user.name, email: result.user.email, password: result.temporaryPassword })
      return
    }
    await setActive.mutateAsync({ id: user.id, active: kind === 'activate' })
    toast.success(kind === 'activate' ? `${user.name} foi reativado.` : `${user.name} foi desativado e desconectado.`)
  }

  const columns: Column<UserListItem>[] = [
    {
      id: 'name',
      header: 'Usuário',
      cell: (u) => (
        <div className="min-w-0">
          <div className="flex items-center gap-2 font-medium">
            <span className="truncate">{u.name}</span>
            {u.id === me?.id && <Badge variant="secondary">Você</Badge>}
          </div>
          <div className="truncate text-xs text-muted-foreground">{u.email}</div>
        </div>
      ),
    },
    {
      id: 'roles',
      header: 'Perfis',
      className: 'hidden md:table-cell',
      cell: (u) => (
        <div className="flex flex-wrap gap-1">
          {u.roles.map((r) => (
            <Badge key={r} variant="outline">
              {r}
            </Badge>
          ))}
        </div>
      ),
    },
    {
      id: 'creci',
      header: 'CRECI',
      className: 'hidden lg:table-cell',
      cell: (u) => (u.creci ? `${u.creci}${u.creciState ? `/${u.creciState}` : ''}` : <span className="text-muted-foreground">—</span>),
    },
    {
      id: 'status',
      header: 'Status',
      cell: (u) =>
        u.isActive ? (
          <Badge className="bg-success/10 text-success">Ativo</Badge>
        ) : (
          <Badge variant="secondary" className="text-muted-foreground">
            Inativo
          </Badge>
        ),
    },
    {
      id: 'lastLogin',
      header: 'Último acesso',
      className: 'hidden sm:table-cell',
      cell: (u) => (u.lastLoginAt ? formatDateTime(u.lastLoginAt) : <span className="text-muted-foreground">Nunca</span>),
    },
  ]

  if (canManage) {
    columns.push({
      id: 'actions',
      header: <span className="sr-only">Ações</span>,
      className: 'w-12 text-right',
      cell: (u) => (
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button variant="ghost" size="icon-sm" aria-label={`Ações para ${u.name}`}>
              <MoreHorizontal />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" className="w-52">
            <DropdownMenuItem onSelect={() => setFormState({ open: true, userId: u.id })}>
              <Pencil /> Editar
            </DropdownMenuItem>
            <DropdownMenuItem onSelect={() => setSessionsUser({ id: u.id, name: u.name })}>
              <MonitorSmartphone /> Sessões ativas
            </DropdownMenuItem>
            <DropdownMenuItem onSelect={() => setConfirm({ kind: 'reset', user: u })}>
              <KeyRound /> Redefinir senha
            </DropdownMenuItem>
            {u.id !== me?.id && (
              <>
                <DropdownMenuSeparator />
                {u.isActive ? (
                  <DropdownMenuItem variant="destructive" onSelect={() => setConfirm({ kind: 'deactivate', user: u })}>
                    <PowerOff /> Desativar
                  </DropdownMenuItem>
                ) : (
                  <DropdownMenuItem onSelect={() => setConfirm({ kind: 'activate', user: u })}>
                    <Power /> Reativar
                  </DropdownMenuItem>
                )}
              </>
            )}
          </DropdownMenuContent>
        </DropdownMenu>
      ),
    })
  }

  const confirmText = confirm && {
    deactivate: {
      title: `Desativar ${confirm.user.name}?`,
      description: 'O usuário perde o acesso imediatamente e todas as sessões abertas são encerradas. O histórico é mantido e ele pode ser reativado depois.',
      label: 'Desativar',
      destructive: true,
    },
    activate: {
      title: `Reativar ${confirm.user.name}?`,
      description: 'O usuário volta a poder entrar no sistema com a senha atual e os perfis que já possuía.',
      label: 'Reativar',
      destructive: false,
    },
    reset: {
      title: `Redefinir a senha de ${confirm.user.name}?`,
      description: 'Uma nova senha temporária será gerada e todas as sessões do usuário serão encerradas. Ele deverá trocá-la no próximo acesso.',
      label: 'Redefinir senha',
      destructive: true,
    },
  }[confirm.kind]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Usuários"
        description="Corretores, funcionários e administradores com acesso ao sistema."
        actions={
          canManage && (
            <Button onClick={() => setFormState({ open: true, userId: null })} disabled={!roles.data}>
              <Plus /> Novo usuário
            </Button>
          )
        }
      />

      <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center">
        <SearchInput
          value={searchText}
          onChange={setSearchText}
          placeholder="Buscar por nome, e-mail ou CRECI"
          label="Buscar usuários"
          className="sm:max-w-sm sm:flex-1"
        />
        <Select value={params.status} onValueChange={(v) => update({ status: v as UserStatusFilter })}>
          <SelectTrigger className="w-full sm:w-40" aria-label="Filtrar por status">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Todos os status</SelectItem>
            <SelectItem value="active">Ativos</SelectItem>
            <SelectItem value="inactive">Inativos</SelectItem>
          </SelectContent>
        </Select>
        <Select
          value={params.roleId ? String(params.roleId) : ALL}
          onValueChange={(v) => update({ role: v === ALL ? null : Number(v) })}
          disabled={!roles.data}
        >
          <SelectTrigger className="w-full sm:w-48" aria-label="Filtrar por perfil">
            <SelectValue placeholder="Todos os perfis" />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todos os perfis</SelectItem>
            {roles.data?.map((r) => (
              <SelectItem key={r.id} value={String(r.id)}>
                {r.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      <DataTable
        label="Usuários"
        columns={columns}
        rows={users.data?.items}
        getRowId={(u) => u.id}
        isPending={users.isPending}
        isFetching={users.isFetching}
        error={users.error}
        onRetry={() => void users.refetch()}
        pagination={
          users.data && {
            page: users.data.page,
            pageSize: users.data.pageSize,
            totalCount: users.data.totalCount,
            onPageChange: (page) => update({ page }),
          }
        }
        empty={
          hasFilters ? (
            <EmptyState
              title="Nenhum usuário encontrado"
              description="Ajuste a busca ou os filtros."
              action={
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    setSearchText('')
                    update({ q: '', status: 'all', role: null })
                  }}
                >
                  Limpar filtros
                </Button>
              }
            />
          ) : (
            <EmptyState
              title="Nenhum usuário cadastrado"
              action={
                canManage && (
                  <Button size="sm" onClick={() => setFormState({ open: true, userId: null })}>
                    <UserPlus /> Cadastrar usuário
                  </Button>
                )
              }
            />
          )
        }
      />

      {canManage && roles.data && (
        <UserFormDialog
          open={formState.open}
          onOpenChange={(open) => setFormState((s) => ({ ...s, open }))}
          userId={formState.userId}
          roles={roles.data}
          onCreated={(result) => {
            setFormState({ open: false, userId: null })
            setTempPassword({ title: 'Usuário criado', userName: result.user.name, email: result.user.email, password: result.temporaryPassword })
          }}
          onUpdated={(name) => {
            setFormState((s) => ({ ...s, open: false }))
            toast.success(`Dados de ${name} atualizados.`)
          }}
        />
      )}

      {confirmText && (
        <ConfirmDialog
          open={confirm !== null}
          onOpenChange={(open) => !open && setConfirm(null)}
          title={confirmText.title}
          description={confirmText.description}
          confirmLabel={confirmText.label}
          destructive={confirmText.destructive}
          onConfirm={runConfirm}
        />
      )}

      <TemporaryPasswordDialog value={tempPassword} onClose={() => setTempPassword(null)} />
      <UserSessionsDialog user={sessionsUser} onClose={() => setSessionsUser(null)} />
    </div>
  )
}
