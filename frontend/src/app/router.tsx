import { createBrowserRouter } from 'react-router'
import { AppLayout } from '@/layouts/AppLayout'
import { ChangePasswordPage } from '@/pages/ChangePasswordPage'
import { HomePage } from '@/pages/HomePage'
import { LoginPage } from '@/pages/LoginPage'
import { NotFoundPage } from '@/pages/NotFoundPage'
import { RequireAuth } from './RequireAuth'
import { RequirePermission } from './RequirePermission'
import { RouteLoading } from './RouteLoading'

// Módulos carregados sob demanda: o pacote inicial fica restrito a login, layout e início.
export const router = createBrowserRouter([
  { path: '/login', element: <LoginPage /> },
  {
    element: <RequireAuth />,
    HydrateFallback: RouteLoading,
    children: [
      { path: '/alterar-senha', element: <ChangePasswordPage /> },
      // Telas de presença: fora do layout (TV da recepção e celular do corretor).
      {
        element: <RequirePermission permission="presence.qr.display" />,
        children: [
          { path: '/presenca/qr', lazy: () => import('@/pages/presence/PresenceQrPage').then((m) => ({ Component: m.PresenceQrPage })) },
        ],
      },
      {
        element: <RequirePermission permission="presence.confirm" />,
        children: [
          { path: '/presenca/confirmar', lazy: () => import('@/pages/presence/PresenceConfirmPage').then((m) => ({ Component: m.PresenceConfirmPage })) },
        ],
      },
      {
        element: <AppLayout />,
        children: [
          { index: true, element: <HomePage /> },
          {
            element: <RequirePermission permission="properties.read" />,
            children: [
              { path: '/imoveis', lazy: () => import('@/pages/properties/PropertiesPage').then((m) => ({ Component: m.PropertiesPage })) },
              { path: '/imoveis/:id', lazy: () => import('@/pages/properties/PropertyDetailPage').then((m) => ({ Component: m.PropertyDetailPage })) },
            ],
          },
          {
            element: <RequirePermission permission="properties.write" />,
            children: [
              { path: '/imoveis/novo', lazy: () => import('@/pages/properties/PropertyFormPage').then((m) => ({ Component: m.PropertyFormPage })) },
              { path: '/imoveis/:id/editar', lazy: () => import('@/pages/properties/PropertyFormPage').then((m) => ({ Component: m.PropertyFormPage })) },
            ],
          },
          {
            element: <RequirePermission permission="owners.read" />,
            children: [{ path: '/proprietarios', lazy: () => import('@/pages/owners/OwnersPage').then((m) => ({ Component: m.OwnersPage })) }],
          },
          {
            element: <RequirePermission permission="clients.read" />,
            children: [{ path: '/clientes', lazy: () => import('@/pages/clients/ClientsPage').then((m) => ({ Component: m.ClientsPage })) }],
          },
          {
            element: <RequirePermission permission="clients.write" />,
            children: [
              { path: '/clientes/novo', lazy: () => import('@/pages/clients/ClientFormPage').then((m) => ({ Component: m.ClientFormPage })) },
              { path: '/clientes/:id', lazy: () => import('@/pages/clients/ClientFormPage').then((m) => ({ Component: m.ClientFormPage })) },
            ],
          },
          {
            element: <RequirePermission permission="leads.read" />,
            children: [
              { path: '/leads', lazy: () => import('@/pages/leads/LeadsPage').then((m) => ({ Component: m.LeadsPage })) },
              { path: '/leads/:id', lazy: () => import('@/pages/leads/LeadDetailPage').then((m) => ({ Component: m.LeadDetailPage })) },
              { path: '/roleta', lazy: () => import('@/pages/roulette/RoulettePage').then((m) => ({ Component: m.RoulettePage })) },
            ],
          },
          {
            element: <RequirePermission permission="negotiations.read" />,
            children: [
              { path: '/negociacoes', lazy: () => import('@/pages/negotiations/NegotiationsPage').then((m) => ({ Component: m.NegotiationsPage })) },
              { path: '/negociacoes/:id', lazy: () => import('@/pages/negotiations/NegotiationDetailPage').then((m) => ({ Component: m.NegotiationDetailPage })) },
            ],
          },
          {
            element: <RequirePermission permission="visits.read" />,
            children: [
              { path: '/visitas', lazy: () => import('@/pages/visits/VisitsPage').then((m) => ({ Component: m.VisitsPage })) },
            ],
          },
          {
            element: <RequirePermission permission="rentals.contracts.read" />,
            children: [
              { path: '/contratos', lazy: () => import('@/pages/contracts/ContractsPage').then((m) => ({ Component: m.ContractsPage })) },
              { path: '/contratos/:id', lazy: () => import('@/pages/contracts/ContractDetailPage').then((m) => ({ Component: m.ContractDetailPage })) },
              { path: '/cobrancas', lazy: () => import('@/pages/charges/ChargesPage').then((m) => ({ Component: m.ChargesPage })) },
              { path: '/cobrancas/:id', lazy: () => import('@/pages/charges/ChargeDetailPage').then((m) => ({ Component: m.ChargeDetailPage })) },
              { path: '/reajustes', lazy: () => import('@/pages/adjustments/AdjustmentsPage').then((m) => ({ Component: m.AdjustmentsPage })) },
            ],
          },
          {
            element: <RequirePermission permission="rentals.contracts.write" />,
            children: [
              { path: '/contratos/novo', lazy: () => import('@/pages/contracts/ContractFormPage').then((m) => ({ Component: m.ContractFormPage })) },
              { path: '/contratos/:id/editar', lazy: () => import('@/pages/contracts/ContractFormPage').then((m) => ({ Component: m.ContractFormPage })) },
            ],
          },
          {
            element: <RequirePermission permission="transfers.calculate" />,
            children: [
              { path: '/repasses', lazy: () => import('@/pages/transfers/TransfersPage').then((m) => ({ Component: m.TransfersPage })) },
              { path: '/repasses/:id', lazy: () => import('@/pages/transfers/TransferDetailPage').then((m) => ({ Component: m.TransferDetailPage })) },
            ],
          },
          {
            element: <RequirePermission permission="maintenance.read" />,
            children: [
              { path: '/manutencoes', lazy: () => import('@/pages/maintenance/MaintenancePage').then((m) => ({ Component: m.MaintenancePage })) },
              { path: '/manutencoes/:id', lazy: () => import('@/pages/maintenance/MaintenanceDetailPage').then((m) => ({ Component: m.MaintenanceDetailPage })) },
            ],
          },
          { path: '/conta', lazy: () => import('@/pages/account/AccountPage').then((m) => ({ Component: m.AccountPage })) },
          {
            element: <RequirePermission permission={['reports.financial', 'reports.commercial']} />,
            children: [{ path: '/relatorios', lazy: () => import('@/pages/reports/ReportsPage').then((m) => ({ Component: m.ReportsPage })) }],
          },
          {
            element: <RequirePermission permission="audit.read" />,
            children: [{ path: '/auditoria', lazy: () => import('@/pages/audit/AuditPage').then((m) => ({ Component: m.AuditPage })) }],
          },
          {
            element: <RequirePermission permission="settings.manage" />,
            children: [{ path: '/configuracoes', lazy: () => import('@/pages/settings/SettingsPage').then((m) => ({ Component: m.SettingsPage })) }],
          },
          {
            element: <RequirePermission permission="users.read" />,
            children: [{ path: '/usuarios', lazy: () => import('@/pages/users/UsersPage').then((m) => ({ Component: m.UsersPage })) }],
          },
          {
            element: <RequirePermission permission="roles.manage" />,
            children: [{ path: '/perfis', lazy: () => import('@/pages/roles/RolesPage').then((m) => ({ Component: m.RolesPage })) }],
          },
        ],
      },
    ],
  },
  { path: '*', element: <NotFoundPage /> },
])
