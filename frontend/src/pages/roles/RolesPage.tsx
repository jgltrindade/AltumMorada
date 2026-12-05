import { AlertCircle, Lock, Loader2, RotateCcw, Save, Users } from 'lucide-react'
import { useMemo, useState } from 'react'
import { toast } from 'sonner'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Checkbox } from '@/components/ui/checkbox'
import { usePermissionCatalog, useRoles, useUpdateRolePermissions } from '@/features/roles/hooks'
import { ADMIN_LOCKED_PERMISSIONS, ADMIN_ROLE_NAME, groupByModule, type PermissionItem, type RoleItem } from '@/features/roles/schemas'
import { errorMessage } from '@/lib/errors'
import { cn } from '@/lib/utils'

export function RolesPage() {
  const roles = useRoles()
  const catalog = usePermissionCatalog()
  const [selectedId, setSelectedId] = useState<number | null>(null)

  const selected = roles.data?.find((r) => r.id === selectedId) ?? roles.data?.[0]

  return (
    <div className="animate-in fade-in duration-300">
      <PageHeader
        title="Perfis de acesso"
        description="Defina o que cada perfil pode fazer. As alterações valem para todos os usuários do perfil a partir da próxima renovação de sessão (até 15 minutos)."
      />
      {roles.isPending || catalog.isPending ? (
        <LoadingBlock rows={5} />
      ) : roles.isError || catalog.isError ? (
        <ErrorState
          error={roles.error ?? catalog.error}
          onRetry={() => {
            void roles.refetch()
            void catalog.refetch()
          }}
        />
      ) : (
        <div className="grid gap-6 lg:grid-cols-[16rem_1fr]">
          <nav aria-label="Perfis" className="flex gap-2 overflow-x-auto lg:flex-col">
            {roles.data.map((role) => (
              <button
                key={role.id}
                type="button"
                onClick={() => setSelectedId(role.id)}
                aria-current={selected?.id === role.id ? 'true' : undefined}
                className={cn(
                  'flex min-w-44 flex-col gap-1 rounded-lg border px-3 py-2.5 text-left transition-colors hover:bg-muted/60',
                  selected?.id === role.id && 'border-primary/40 bg-primary/5 hover:bg-primary/5',
                )}
              >
                <span className="text-sm font-medium">{role.name}</span>
                <span className="flex items-center gap-1 text-xs text-muted-foreground">
                  <Users className="size-3" /> {role.userCount} {role.userCount === 1 ? 'usuário' : 'usuários'} · {role.permissions.length} permissões
                </span>
              </button>
            ))}
          </nav>
          {selected && <RoleEditor key={`${selected.id}-${selected.permissions.join(',')}`} role={selected} catalog={catalog.data} />}
        </div>
      )}
    </div>
  )
}

function RoleEditor({ role, catalog }: { role: RoleItem; catalog: PermissionItem[] }) {
  const [checked, setChecked] = useState(() => new Set(role.permissions))
  const [error, setError] = useState<string | null>(null)
  const update = useUpdateRolePermissions()
  const groups = useMemo(() => groupByModule(catalog), [catalog])
  const isAdmin = role.name === ADMIN_ROLE_NAME
  const isLocked = (code: string) => isAdmin && ADMIN_LOCKED_PERMISSIONS.includes(code)

  const original = useMemo(() => new Set(role.permissions), [role.permissions])
  const added = [...checked].filter((c) => !original.has(c)).length
  const removed = [...original].filter((c) => !checked.has(c)).length
  const dirty = added + removed > 0

  const toggle = (code: string, on: boolean) =>
    setChecked((prev) => {
      const next = new Set(prev)
      if (on) next.add(code)
      else next.delete(code)
      return next
    })

  const toggleGroup = (items: PermissionItem[], on: boolean) =>
    setChecked((prev) => {
      const next = new Set(prev)
      for (const p of items) {
        if (isLocked(p.code)) continue
        if (on) next.add(p.code)
        else next.delete(p.code)
      }
      return next
    })

  const save = () => {
    setError(null)
    update.mutate(
      { id: role.id, permissions: [...checked].sort() },
      {
        onSuccess: () => toast.success(`Permissões do perfil ${role.name} salvas.`),
        onError: (e) => setError(errorMessage(e)),
      },
    )
  }

  return (
    <Card className="min-w-0">
      <CardHeader className="flex flex-col gap-3 border-b sm:flex-row sm:items-start sm:justify-between">
        <div className="space-y-1">
          <CardTitle className="flex items-center gap-2">
            {role.name}
            {role.isSystem && <Badge variant="secondary">Perfil do sistema</Badge>}
          </CardTitle>
          {role.description && <CardDescription>{role.description}</CardDescription>}
        </div>
        <div className="flex shrink-0 items-center gap-2">
          <Button variant="outline" size="sm" disabled={!dirty || update.isPending} onClick={() => setChecked(new Set(role.permissions))}>
            <RotateCcw /> Descartar
          </Button>
          <Button size="sm" disabled={!dirty || update.isPending} onClick={save}>
            {update.isPending ? <Loader2 className="animate-spin" /> : <Save />}
            Salvar{dirty ? ` (${added + removed})` : ''}
          </Button>
        </div>
      </CardHeader>
      <CardContent className="space-y-6 pt-4">
        {error && (
          <Alert variant="destructive">
            <AlertCircle />
            <AlertDescription>{error}</AlertDescription>
          </Alert>
        )}
        {isAdmin && (
          <p className="flex items-center gap-2 text-xs text-muted-foreground">
            <Lock className="size-3.5" /> O Administrador sempre mantém a gestão de usuários e de perfis, para que o sistema não fique sem quem administre.
          </p>
        )}
        {groups.map(({ module, items }) => {
          const count = items.filter((p) => checked.has(p.code)).length
          const all = count === items.length
          return (
            <section key={module} aria-labelledby={`module-${module}`}>
              <div className="mb-2 flex items-center justify-between gap-2 border-b pb-2">
                <h3 id={`module-${module}`} className="text-sm font-semibold">
                  {module} <span className="font-normal text-muted-foreground">· {count}/{items.length}</span>
                </h3>
                <Button variant="link" size="xs" onClick={() => toggleGroup(items, !all)}>
                  {all ? 'Desmarcar todas' : 'Marcar todas'}
                </Button>
              </div>
              <div className="grid gap-1 sm:grid-cols-2">
                {items.map((p) => {
                  const locked = isLocked(p.code)
                  return (
                    <label
                      key={p.code}
                      htmlFor={`perm-${p.code}`}
                      className={cn('flex items-start gap-3 rounded-md px-2 py-2 hover:bg-muted/50', locked ? 'cursor-not-allowed opacity-70' : 'cursor-pointer')}
                    >
                      <Checkbox
                        id={`perm-${p.code}`}
                        checked={checked.has(p.code)}
                        disabled={locked}
                        onCheckedChange={(v) => toggle(p.code, v === true)}
                        className="mt-0.5"
                      />
                      <span className="grid gap-0.5">
                        <span className="text-sm leading-snug">{p.description}</span>
                        <span className="font-mono text-[11px] text-muted-foreground">{p.code}</span>
                      </span>
                    </label>
                  )
                })}
              </div>
            </section>
          )
        })}
      </CardContent>
    </Card>
  )
}
