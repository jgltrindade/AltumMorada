import { createBrowserRouter } from 'react-router'
import { AppLayout } from '@/layouts/AppLayout'
import { ChangePasswordPage } from '@/pages/ChangePasswordPage'
import { HomePage } from '@/pages/HomePage'
import { LoginPage } from '@/pages/LoginPage'
import { NotFoundPage } from '@/pages/NotFoundPage'
import { RequireAuth } from './RequireAuth'
import { RequirePermission } from './RequirePermission'

// Módulos carregados sob demanda: o pacote inicial fica restrito a login, layout e início.
export const router = createBrowserRouter([
  { path: '/login', element: <LoginPage /> },
  {
    element: <RequireAuth />,
    children: [
      { path: '/alterar-senha', element: <ChangePasswordPage /> },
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
