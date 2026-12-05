import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, KeyRound, Loader2, ShieldAlert } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { useNavigate } from 'react-router'
import { toast } from 'sonner'
import { BrandWordmark } from '@/components/brand/BrandMark'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useChangePassword, useLogout, useSession } from '@/features/auth/hooks'
import { changePasswordFormSchema, type ChangePasswordForm } from '@/features/auth/schemas'
import { applyApiErrors } from '@/lib/form-errors'

const fields = ['currentPassword', 'newPassword', 'confirmPassword'] as const

export function ChangePasswordPage() {
  const session = useSession()
  const changePassword = useChangePassword()
  const logout = useLogout()
  const navigate = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)
  const forced = session.data?.mustChangePassword ?? false

  const form = useForm<ChangePasswordForm>({
    resolver: zodResolver(changePasswordFormSchema),
    defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
  })
  const { errors } = form.formState

  const onSubmit = form.handleSubmit(async ({ currentPassword, newPassword }) => {
    setFormError(null)
    try {
      await changePassword.mutateAsync({ currentPassword, newPassword })
      toast.success('Senha alterada. As demais sessões foram encerradas.')
      navigate('/', { replace: true })
    } catch (error) {
      setFormError(applyApiErrors(error, fields, form.setError))
    }
  })

  const labels: Record<(typeof fields)[number], { label: string; autoComplete: string }> = {
    currentPassword: { label: forced ? 'Senha temporária' : 'Senha atual', autoComplete: 'current-password' },
    newPassword: { label: 'Nova senha', autoComplete: 'new-password' },
    confirmPassword: { label: 'Confirmar nova senha', autoComplete: 'new-password' },
  }

  return (
    <div className="flex min-h-svh flex-col items-center justify-center gap-8 bg-background p-6">
      <BrandWordmark />
      <Card className="w-full max-w-md animate-in fade-in slide-in-from-bottom-2 duration-500">
        <CardHeader>
          <CardTitle className="flex items-center gap-2">
            <KeyRound className="size-5 text-primary" /> Alterar senha
          </CardTitle>
          <CardDescription>Mínimo de 10 caracteres, com letras e números.</CardDescription>
        </CardHeader>
        <CardContent className="space-y-5">
          {forced && (
            <Alert>
              <ShieldAlert />
              <AlertTitle>Troca de senha obrigatória</AlertTitle>
              <AlertDescription>Defina uma senha pessoal para continuar usando o sistema.</AlertDescription>
            </Alert>
          )}
          {formError && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{formError}</AlertDescription>
            </Alert>
          )}
          <form onSubmit={onSubmit} className="space-y-4" noValidate>
            {fields.map((name) => (
              <div key={name} className="space-y-2">
                <Label htmlFor={name}>{labels[name].label}</Label>
                <Input id={name} type="password" autoComplete={labels[name].autoComplete} aria-invalid={!!errors[name]} {...form.register(name)} />
                {errors[name] && <p className="text-sm text-destructive">{errors[name]?.message}</p>}
              </div>
            ))}
            <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
              {forced ? (
                <Button type="button" variant="ghost" disabled={logout.isPending} onClick={() => logout.mutate(undefined, { onSettled: () => navigate('/login', { replace: true }) })}>
                  Sair
                </Button>
              ) : (
                <Button type="button" variant="ghost" onClick={() => navigate(-1)}>
                  Cancelar
                </Button>
              )}
              <Button type="submit" disabled={changePassword.isPending}>
                {changePassword.isPending && <Loader2 className="animate-spin" />}
                Salvar nova senha
              </Button>
            </div>
          </form>
        </CardContent>
      </Card>
    </div>
  )
}
