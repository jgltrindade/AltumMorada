import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, Loader2 } from 'lucide-react'
import { useEffect, useMemo, useState } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import type { RoleItem } from '@/features/roles/schemas'
import { applyApiErrors } from '@/lib/form-errors'
import { ApiError } from '@/services/http'
import { useCreateUser, useUpdateUser, useUser } from '../hooks'
import {
  BRAZIL_STATES,
  BROKER_ROLE_NAME,
  emptyUserForm,
  formToRequest,
  makeUserFormSchema,
  userToForm,
  type UserFormValues,
  type UserWithTemporaryPassword,
} from '../schemas'

const FIELDS = ['name', 'email', 'phone', 'jobTitle', 'creci', 'creciState', 'roleIds'] as const
const NO_STATE = '__none'

interface UserFormDialogProps {
  open: boolean
  onOpenChange: (open: boolean) => void
  /** null = novo usuário. */
  userId: number | null
  roles: RoleItem[]
  onCreated: (result: UserWithTemporaryPassword) => void
  onUpdated: (name: string) => void
}

export function UserFormDialog({ open, onOpenChange, userId, roles, onCreated, onUpdated }: UserFormDialogProps) {
  const isEdit = userId !== null
  const detail = useUser(open && isEdit ? userId : null)
  // A mensagem de conflito precisa sobreviver à remontagem do formulário com a versão recarregada.
  const [conflict, setConflict] = useState<string | null>(null)
  const handleOpenChange = (next: boolean) => {
    if (!next) setConflict(null)
    onOpenChange(next)
  }

  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent className="max-h-[92svh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>{isEdit ? 'Editar usuário' : 'Novo usuário'}</DialogTitle>
          <DialogDescription>
            {isEdit
              ? 'Altere os dados cadastrais e os perfis de acesso.'
              : 'Uma senha temporária será gerada e exibida uma única vez; o usuário deverá trocá-la no primeiro acesso.'}
          </DialogDescription>
        </DialogHeader>
        {isEdit && detail.isPending ? (
          <LoadingBlock rows={4} />
        ) : isEdit && detail.isError ? (
          <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
        ) : (
          <UserForm
            key={isEdit ? `${userId}-${detail.data?.version ?? 0}` : 'new'}
            userId={userId}
            initial={isEdit && detail.data ? userToForm(detail.data) : emptyUserForm}
            version={detail.data?.version}
            roles={roles}
            initialError={conflict}
            onCancel={() => handleOpenChange(false)}
            onCreated={onCreated}
            onUpdated={onUpdated}
            onConflict={(message) => {
              setConflict(message)
              void detail.refetch()
            }}
          />
        )}
      </DialogContent>
    </Dialog>
  )
}

function UserForm({
  userId,
  initial,
  version,
  roles,
  initialError,
  onCancel,
  onCreated,
  onUpdated,
  onConflict,
}: {
  userId: number | null
  initial: UserFormValues
  version: number | undefined
  roles: RoleItem[]
  initialError: string | null
  onCancel: () => void
  onCreated: (result: UserWithTemporaryPassword) => void
  onUpdated: (name: string) => void
  onConflict: (message: string) => void
}) {
  const brokerRoleId = roles.find((r) => r.name === BROKER_ROLE_NAME)?.id
  const schema = useMemo(() => makeUserFormSchema(brokerRoleId), [brokerRoleId])
  const form = useForm<UserFormValues>({ resolver: zodResolver(schema), defaultValues: initial })
  const { errors, isSubmitting } = form.formState
  const [formError, setFormError] = useState<string | null>(initialError)
  const create = useCreateUser()
  const update = useUpdateUser()

  const roleIds = useWatch({ control: form.control, name: 'roleIds' })
  const isBroker = brokerRoleId !== undefined && roleIds.includes(brokerRoleId)

  // Revalida CRECI/UF quando o perfil Corretor é marcado/desmarcado após uma tentativa de envio.
  useEffect(() => {
    if (form.formState.isSubmitted) void form.trigger(['creci', 'creciState'])
  }, [isBroker, form])

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    const body = formToRequest(values)
    try {
      if (userId === null) {
        onCreated(await create.mutateAsync(body))
      } else {
        const updated = await update.mutateAsync({ id: userId, body: { ...body, version: version ?? 0 } })
        onUpdated(updated.name)
      }
    } catch (error) {
      if (error instanceof ApiError && error.status === 409) {
        const message = 'Este usuário foi alterado por outra pessoa. Os dados mais recentes foram carregados; revise e salve novamente.'
        setFormError(message)
        onConflict(message)
        return
      }
      setFormError(applyApiErrors(error, FIELDS, form.setError))
    }
  })

  return (
    <form onSubmit={onSubmit} noValidate className="space-y-5">
      {formError && (
        <Alert variant="destructive">
          <AlertCircle />
          <AlertDescription>{formError}</AlertDescription>
        </Alert>
      )}

      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="user-name" label="Nome" required error={errors.name?.message} className="sm:col-span-2">
          <Input autoComplete="off" autoFocus {...fieldA11y('user-name', errors.name?.message)} {...form.register('name')} />
        </FormField>
        <FormField id="user-email" label="E-mail" required error={errors.email?.message} hint="Usado para entrar no sistema.">
          <Input type="email" autoComplete="off" {...fieldA11y('user-email', errors.email?.message, true)} {...form.register('email')} />
        </FormField>
        <FormField id="user-phone" label="Telefone" error={errors.phone?.message}>
          <Input type="tel" autoComplete="off" {...fieldA11y('user-phone', errors.phone?.message)} {...form.register('phone')} />
        </FormField>
        <FormField id="user-job" label="Cargo" error={errors.jobTitle?.message} className="sm:col-span-2">
          <Input autoComplete="off" {...fieldA11y('user-job', errors.jobTitle?.message)} {...form.register('jobTitle')} />
        </FormField>
      </div>

      <fieldset className="space-y-2">
        <legend className="mb-2 text-sm font-medium">
          Perfis de acesso <span className="text-destructive" aria-hidden="true">*</span>
        </legend>
        <Controller
          control={form.control}
          name="roleIds"
          render={({ field }) => (
            <div className="grid gap-2 sm:grid-cols-2" aria-invalid={!!errors.roleIds} aria-describedby={errors.roleIds ? 'user-roles-error' : undefined}>
              {roles.map((role) => {
                const checked = field.value.includes(role.id)
                const checkboxId = `user-role-${role.id}`
                return (
                  <label
                    key={role.id}
                    htmlFor={checkboxId}
                    className="flex cursor-pointer items-start gap-3 rounded-lg border p-3 transition-colors has-[[data-state=checked]]:border-primary/40 has-[[data-state=checked]]:bg-primary/5"
                  >
                    <Checkbox
                      id={checkboxId}
                      aria-describedby={role.description ? `${checkboxId}-desc` : undefined}
                      checked={checked}
                      onCheckedChange={(next) =>
                        field.onChange(next === true ? [...field.value, role.id] : field.value.filter((id) => id !== role.id))
                      }
                      className="mt-0.5"
                    />
                    <span className="grid gap-0.5">
                      <span className="text-sm font-medium leading-none">{role.name}</span>
                      {role.description && (
                        <span id={`${checkboxId}-desc`} className="text-xs text-muted-foreground">
                          {role.description}
                        </span>
                      )}
                    </span>
                  </label>
                )
              })}
            </div>
          )}
        />
        {errors.roleIds && (
          <p id="user-roles-error" className="text-sm text-destructive">
            {errors.roleIds.message}
          </p>
        )}
      </fieldset>

      <div className="grid gap-4 sm:grid-cols-[1fr_8rem]">
        <FormField
          id="user-creci"
          label="CRECI"
          required={isBroker}
          error={errors.creci?.message}
          hint={isBroker ? 'Obrigatório para corretores.' : undefined}
        >
          <Input autoComplete="off" {...fieldA11y('user-creci', errors.creci?.message, isBroker)} {...form.register('creci')} />
        </FormField>
        <FormField id="user-creci-state" label="UF" required={isBroker} error={errors.creciState?.message}>
          <Controller
            control={form.control}
            name="creciState"
            render={({ field }) => (
              <Select value={field.value || NO_STATE} onValueChange={(v) => field.onChange(v === NO_STATE ? '' : v)}>
                <SelectTrigger className="w-full" {...fieldA11y('user-creci-state', errors.creciState?.message)}>
                  <SelectValue placeholder="—" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value={NO_STATE}>—</SelectItem>
                  {BRAZIL_STATES.map((uf) => (
                    <SelectItem key={uf} value={uf}>
                      {uf}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            )}
          />
        </FormField>
      </div>

      <DialogFooter>
        <Button type="button" variant="outline" onClick={onCancel} disabled={isSubmitting}>
          Cancelar
        </Button>
        <Button type="submit" disabled={isSubmitting}>
          {isSubmitting && <Loader2 className="animate-spin" />}
          {userId === null ? 'Criar usuário' : 'Salvar alterações'}
        </Button>
      </DialogFooter>
    </form>
  )
}
