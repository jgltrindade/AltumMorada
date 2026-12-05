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
