import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, Eye, EyeOff, Loader2, LogIn } from 'lucide-react'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { Navigate, useNavigate, useSearchParams } from 'react-router'
import loginPhoto from '@/assets/login-imovel.jpg'
import { BrandWordmark } from '@/components/brand/BrandMark'
import { WaveDivider } from '@/components/brand/WaveDivider'
import { FullScreenLoader } from '@/components/feedback/States'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useLogin, useSession } from '@/features/auth/hooks'
import { loginFormSchema, type LoginForm } from '@/features/auth/schemas'
import { applyApiErrors } from '@/lib/form-errors'

/** Aceita apenas caminhos internos como destino após o login (evita redirecionamento aberto). */
function safeRedirect(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/'
}

export function LoginPage() {
  const session = useSession()
  const login = useLogin()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const [showPassword, setShowPassword] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)
  const redirect = safeRedirect(params.get('redirect'))

  const form = useForm<LoginForm>({ resolver: zodResolver(loginFormSchema), defaultValues: { email: '', password: '' } })
  const { errors } = form.formState

  if (session.isPending) return <FullScreenLoader />
  if (session.data) return <Navigate to={session.data.mustChangePassword ? '/alterar-senha' : redirect} replace />

  const onSubmit = form.handleSubmit(async (values) => {
    setFormError(null)
    try {
      const user = await login.mutateAsync(values)
      navigate(user.mustChangePassword ? '/alterar-senha' : redirect, { replace: true })
    } catch (error) {
      setFormError(applyApiErrors(error, ['email', 'password'], form.setError))
      form.resetField('password')
    }
  })

  return (
    <div className="grid min-h-svh grid-rows-[auto_1fr] lg:grid-cols-[1.1fr_1fr] lg:grid-rows-none">
      {/* No celular a foto fica no topo (com a onda na horizontal); no desktop, à esquerda (onda na vertical). */}
      <aside className="relative flex h-[42svh] min-h-72 flex-col justify-between overflow-hidden bg-primary px-6 pt-6 pb-16 text-white sm:px-12 lg:h-auto lg:p-12">
        {/* Foto ilustrativa (imóvel fictício, gerada para o projeto); servida localmente por causa da CSP. */}
        <img src={loginPhoto} alt="" className="absolute inset-0 size-full object-cover object-[50%_35%] lg:object-center" />
        <div className="pointer-events-none absolute inset-0 bg-gradient-to-b from-primary/60 via-transparent via-40% to-primary" />
        <WaveDivider />
        <BrandWordmark inverted className="relative" />
        <div className="relative max-w-md space-y-8">
          <div className="space-y-2 lg:space-y-4">
            <p className="text-2xl font-bold uppercase tracking-[0.18em] text-white lg:text-4xl">Altum Morada</p>
            <h1 className="text-base font-semibold leading-snug text-white lg:text-2xl">Imóveis, locações e finanças em um só lugar.</h1>
            <p className="hidden text-sm leading-relaxed text-white/85 lg:block">
              Cadastro de imóveis e ofertas, contratos de locação, cobranças, repasses e acompanhamento comercial — com
              histórico completo e controle de acesso por perfil.
            </p>
          </div>
          <p className="hidden text-xs text-white/70 lg:block">Uso interno · acesso restrito a colaboradores autorizados</p>
        </div>
      </aside>

      <main className="flex items-start justify-center px-6 pt-4 pb-10 sm:p-12 lg:items-center">
        <div className="w-full max-w-sm space-y-8 animate-in fade-in slide-in-from-bottom-2 duration-500">
          <div className="space-y-1.5">
            <h2 className="text-2xl font-semibold tracking-tight">Entrar</h2>
            <p className="text-sm text-muted-foreground">Use seu e-mail corporativo e senha.</p>
          </div>

          {formError && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{formError}</AlertDescription>
            </Alert>
          )}

          <form onSubmit={onSubmit} className="space-y-5" noValidate>
            <div className="space-y-2">
              <Label htmlFor="email">E-mail</Label>
              <Input id="email" type="email" autoComplete="username" autoFocus aria-invalid={!!errors.email} {...form.register('email')} />
              {errors.email && <p className="text-sm text-destructive">{errors.email.message}</p>}
            </div>
            <div className="space-y-2">
              <Label htmlFor="password">Senha</Label>
              <div className="relative">
                <Input
                  id="password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete="current-password"
                  className="pr-10"
                  aria-invalid={!!errors.password}
                  {...form.register('password')}
                />
                <button
                  type="button"
                  onClick={() => setShowPassword((v) => !v)}
                  className="absolute inset-y-0 right-0 flex w-10 items-center justify-center text-muted-foreground hover:text-foreground"
                  aria-label={showPassword ? 'Ocultar senha' : 'Mostrar senha'}
                >
                  {showPassword ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
                </button>
              </div>
              {errors.password && <p className="text-sm text-destructive">{errors.password.message}</p>}
            </div>
            <Button type="submit" className="w-full" size="lg" disabled={login.isPending}>
              {login.isPending ? <Loader2 className="animate-spin" /> : <LogIn />}
              {login.isPending ? 'Entrando…' : 'Entrar'}
            </Button>
          </form>
          <p className="text-center text-xs text-muted-foreground">Esqueceu a senha? Solicite a redefinição a um administrador.</p>
        </div>
      </main>
    </div>
  )
}
