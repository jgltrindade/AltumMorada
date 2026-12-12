import { Link, useMatch } from 'react-router'
import { navBadge, visibleNavigation, type AlertSeverity, type NavItem } from '@/app/navigation'
import { BrandMark } from '@/components/brand/BrandMark'
import { UserMenu } from '@/components/layout/UserMenu'
import {
  Sidebar,
  SidebarContent,
  SidebarFooter,
  SidebarGroup,
  SidebarGroupContent,
  SidebarGroupLabel,
  SidebarHeader,
  SidebarMenu,
  SidebarMenuButton,
  SidebarMenuItem,
  SidebarRail,
  useSidebar,
} from '@/components/ui/sidebar'
import { useSession } from '@/features/auth/hooks'
import { useDashboard } from '@/features/dashboard/hooks'
import type { DashboardAlert } from '@/features/dashboard/schemas'
import { cn } from '@/lib/utils'

const NO_ALERTS: DashboardAlert[] = []

export function AppSidebar() {
  const { data: user } = useSession()
  const { isMobile, setOpenMobile } = useSidebar()
  // Mesma consulta do Início (cache compartilhado): os contadores do menu vêm dos alertas do dashboard.
  const dashboard = useDashboard()
  const alerts = dashboard.data?.alerts ?? NO_ALERTS
  const groups = visibleNavigation(user?.permissions ?? [])
  const closeOnMobile = () => {
    if (isMobile) setOpenMobile(false)
  }

  return (
    <Sidebar collapsible="icon">
      <SidebarHeader className="pt-4">
        <SidebarMenu>
          <SidebarMenuItem>
            <SidebarMenuButton size="lg" asChild tooltip="Altum Morada">
              <Link to="/" onClick={closeOnMobile}>
                <span className="flex size-8 shrink-0 items-center justify-center rounded-lg bg-sidebar-primary text-sidebar-primary-foreground">
                  <BrandMark className="size-7" />
                </span>
                <div className="grid leading-tight">
                  <span className="truncate font-bold text-foreground">Altum Morada</span>
                  <span className="truncate text-xs text-muted-foreground">Gestão imobiliária</span>
                </div>
              </Link>
            </SidebarMenuButton>
          </SidebarMenuItem>
        </SidebarMenu>
      </SidebarHeader>

      <SidebarContent>
        {groups.map((group) => (
          <SidebarGroup key={group.label}>
            <SidebarGroupLabel className="text-xs font-semibold text-muted-foreground">{group.label}</SidebarGroupLabel>
            <SidebarGroupContent>
              <SidebarMenu>
                {group.items.map((item) => (
                  <NavMenuItem key={item.to} item={item} badge={navBadge(item, alerts)} onNavigate={closeOnMobile} />
                ))}
              </SidebarMenu>
            </SidebarGroupContent>
          </SidebarGroup>
        ))}
      </SidebarContent>

      <SidebarFooter className="border-t border-sidebar-border">
        <UserMenu />
      </SidebarFooter>
      <SidebarRail />
    </Sidebar>
  )
}

const BADGE_TONE: Record<AlertSeverity, { className: string; label: string }> = {
  danger: { className: 'bg-destructive/10 text-destructive', label: 'crítica(s)' },
  warning: { className: 'bg-warning/15 text-amber-800', label: 'de atenção' },
  info: { className: 'bg-accent text-accent-foreground', label: 'pendente(s)' },
}

function NavMenuItem({ item, badge, onNavigate }: { item: NavItem; badge: ReturnType<typeof navBadge>; onNavigate: () => void }) {
  const isActive = useMatch({ path: item.to, end: item.end ?? false }) !== null
  const tone = badge ? BADGE_TONE[badge.severity] : null
  return (
    <SidebarMenuItem>
      <SidebarMenuButton asChild isActive={isActive} tooltip={badge ? `${item.label} · ${badge.count}` : item.label} className="h-9 data-active:font-semibold">
        <Link to={item.to} onClick={onNavigate} aria-current={isActive ? 'page' : undefined}>
          <item.icon />
          <span className="min-w-0 flex-1 truncate">{item.label}</span>
          {badge && tone && (
            <span className={cn('ml-auto rounded-full px-2 py-0.5 text-xs font-semibold tabular-nums group-data-[collapsible=icon]:hidden', tone.className)}>
              {badge.count}
              <span className="sr-only"> {tone.label}</span>
            </span>
          )}
        </Link>
      </SidebarMenuButton>
    </SidebarMenuItem>
  )
}
