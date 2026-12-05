import { Link, useMatch } from 'react-router'
import { visibleNavigation, type NavItem } from '@/app/navigation'
import { BrandMark } from '@/components/brand/BrandMark'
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

export function AppSidebar() {
  const { data: user } = useSession()
  const { isMobile, setOpenMobile } = useSidebar()
  const groups = visibleNavigation(user?.permissions ?? [])
  const closeOnMobile = () => {
    if (isMobile) setOpenMobile(false)
  }

  return (
    <Sidebar collapsible="icon">
      <SidebarHeader>
        <SidebarMenu>
          <SidebarMenuItem>
            <SidebarMenuButton size="lg" asChild tooltip="Altum Morada">
              <Link to="/" onClick={closeOnMobile}>
                <BrandMark className="size-8 shrink-0 text-sidebar-primary" />
                <div className="grid leading-tight">
                  <span className="truncate font-semibold text-sidebar-primary">Altum Morada</span>
                  <span className="truncate text-[11px] uppercase tracking-[0.14em] text-sidebar-foreground/60">Gestão imobiliária</span>
                </div>
              </Link>
            </SidebarMenuButton>
          </SidebarMenuItem>
        </SidebarMenu>
      </SidebarHeader>

      <SidebarContent>
        {groups.map((group) => (
          <SidebarGroup key={group.label}>
            <SidebarGroupLabel>{group.label}</SidebarGroupLabel>
            <SidebarGroupContent>
              <SidebarMenu>
                {group.items.map((item) => (
                  <NavMenuItem key={item.to} item={item} onNavigate={closeOnMobile} />
                ))}
              </SidebarMenu>
            </SidebarGroupContent>
          </SidebarGroup>
        ))}
      </SidebarContent>

      <SidebarFooter>
        <p className="px-2 text-[11px] text-sidebar-foreground/45 group-data-[collapsible=icon]:hidden">Uso interno · rede local</p>
      </SidebarFooter>
      <SidebarRail />
    </Sidebar>
  )
}

function NavMenuItem({ item, onNavigate }: { item: NavItem; onNavigate: () => void }) {
  const isActive = useMatch({ path: item.to, end: item.end ?? false }) !== null
  return (
    <SidebarMenuItem>
      <SidebarMenuButton asChild isActive={isActive} tooltip={item.label}>
        <Link to={item.to} onClick={onNavigate} aria-current={isActive ? 'page' : undefined}>
          <item.icon />
          <span>{item.label}</span>
        </Link>
      </SidebarMenuButton>
    </SidebarMenuItem>
  )
}
