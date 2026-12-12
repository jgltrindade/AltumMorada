import { Link, Outlet } from 'react-router'
import { AppSidebar } from '@/components/layout/AppSidebar'
import { BrandMark } from '@/components/brand/BrandMark'
import { SidebarInset, SidebarProvider, SidebarTrigger } from '@/components/ui/sidebar'

/**
 * Estrutura das páginas autenticadas: barra lateral branca com o usuário no rodapé. No desktop ela recolhe para
 * ícones pela borda (ou Ctrl+B); no celular vira gaveta, aberta pelo cabeçalho, que só existe nessa largura.
 */
export function AppLayout() {
  return (
    <SidebarProvider>
      <AppSidebar />
      <SidebarInset className="min-w-0 bg-background">
        <header className="sticky top-0 z-10 flex h-14 shrink-0 items-center gap-3 border-b bg-card px-3 md:hidden">
          <SidebarTrigger aria-label="Abrir menu" />
          <Link to="/" className="flex items-center gap-2 font-bold">
            <span className="flex size-7 items-center justify-center rounded-md bg-primary text-primary-foreground">
              <BrandMark className="size-6" />
            </span>
            Altum Morada
          </Link>
        </header>
        <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 lg:px-9 lg:py-8">
          <Outlet />
        </main>
      </SidebarInset>
    </SidebarProvider>
  )
}
