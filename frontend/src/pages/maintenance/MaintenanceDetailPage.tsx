import { DocumentsCard } from '@/features/documents/components/Documents'
import { ArrowLeft, ArrowRightLeft, Pencil } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { MaintenancePriorityBadge, MaintenanceStatusBadge } from '@/features/rentals/components/badges'
import { MaintenanceFormDialog, MaintenanceStatusDialog } from '@/features/rentals/components/MaintenanceDialogs'
import { useMaintenance } from '@/features/rentals/hooks'
import {
  isOpenMaintenance,
  MAINTENANCE_CHARGE_TO_LABEL,
  MAINTENANCE_REQUESTER_LABEL,
  MAINTENANCE_STATUS_LABEL,
  maintenanceTransitions,
  type MaintenanceDetail,
  type MaintenanceStatus,
} from '@/features/rentals/schemas'
import { formatCurrency, formatDateTime } from '@/lib/format'

export function MaintenanceDetailPage() {
  const id = Number(useParams().id)
  const maintenance = useMaintenance(id)
  if (maintenance.isPending) return <LoadingBlock rows={6} />
  if (maintenance.error || !maintenance.data) return <ErrorState error={maintenance.error} onRetry={() => void maintenance.refetch()} />
  return <MaintenanceView m={maintenance.data} />
}

function MaintenanceView({ m }: { m: MaintenanceDetail }) {
  const { data: me } = useSession()
  const canWrite = hasPermission(me, 'maintenance.write')
  const [editing, setEditing] = useState(false)
  const [target, setTarget] = useState<MaintenanceStatus | null>(null)
  const transitions = maintenanceTransitions(m.status)

  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2" asChild>
        <Link to="/manutencoes">
          <ArrowLeft /> Manutenções
        </Link>
      </Button>
      <PageHeader
        title={`${m.code} · ${m.title}`}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <MaintenanceStatusBadge status={m.status} />
            <MaintenancePriorityBadge priority={m.priority} />
            <span>
              {m.propertyCode} · {m.propertyTitle}
            </span>
          </span>
        }
        actions={
          canWrite &&
          isOpenMaintenance(m.status) && (
            <>
              <Button variant="outline" onClick={() => setEditing(true)}>
                <Pencil /> Editar
              </Button>
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button>
                    <ArrowRightLeft /> Situação
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" className="w-48">
                  <DropdownMenuLabel>Mover para</DropdownMenuLabel>
                  {transitions.map((s) => (
                    <DropdownMenuItem key={s} variant={s === 'Cancelada' ? 'destructive' : 'default'} onSelect={() => setTarget(s)}>
                      {MAINTENANCE_STATUS_LABEL[s]}
                    </DropdownMenuItem>
                  ))}
                </DropdownMenuContent>
              </DropdownMenu>
            </>
          )
        }
      />

      <div className="grid gap-4 lg:grid-cols-3">
        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle className="text-base">Solicitação</CardTitle>
          </CardHeader>
          <CardContent className="space-y-4 text-sm">
            <p className="whitespace-pre-line">{m.description}</p>
            <dl className="grid gap-x-6 gap-y-3 sm:grid-cols-3">
              <div>
                <dt className="text-xs text-muted-foreground">Solicitante</dt>
                <dd>
                  {m.requesterName} ({MAINTENANCE_REQUESTER_LABEL[m.requestedByType].toLowerCase()})
                </dd>
              </div>
              <div>
                <dt className="text-xs text-muted-foreground">Contrato</dt>
                <dd>
                  {m.contractId ? (
                    <Link to={`/contratos/${m.contractId}`} className="text-primary hover:underline">
                      {m.contractCode}
                    </Link>
                  ) : (
                    'Sem contrato'
                  )}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-muted-foreground">Responsável</dt>
                <dd>{m.responsibleUserName ?? '—'}</dd>
              </div>
              <div>
                <dt className="text-xs text-muted-foreground">Custo</dt>
                <dd className="tabular-nums">{formatCurrency(m.costAmount)}</dd>
              </div>
              <div>
                <dt className="text-xs text-muted-foreground">Quem paga</dt>
                <dd>{m.chargeTo ? MAINTENANCE_CHARGE_TO_LABEL[m.chargeTo] : '—'}</dd>
              </div>
              <div>
                <dt className="text-xs text-muted-foreground">Dedução em repasse</dt>
                <dd>{m.deductedInTransferCode ?? '—'}</dd>
              </div>
            </dl>
            <p className="text-xs text-muted-foreground">
              Aberta em {formatDateTime(m.createdAt)}
              {m.completedAt ? ` · concluída em ${formatDateTime(m.completedAt)}` : ''}
            </p>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle className="text-base">Histórico</CardTitle>
          </CardHeader>
          <CardContent>
            <ol className="space-y-3 border-l pl-4 text-sm">
              {m.events.map((e) => (
                <li key={e.id}>
                  <div className="font-medium">
                    {e.fromStatus ? `${MAINTENANCE_STATUS_LABEL[e.fromStatus]} → ` : ''}
                    {MAINTENANCE_STATUS_LABEL[e.toStatus]}
                  </div>
                  {e.comment && <p className="text-muted-foreground">{e.comment}</p>}
                  <div className="text-xs text-muted-foreground">
                    {e.createdByName ?? 'Sistema'} · {formatDateTime(e.createdAt)}
                  </div>
                </li>
              ))}
            </ol>
          </CardContent>
        </Card>
      </div>

      <div className="mt-4">
        <DocumentsCard target="Manutencao" targetId={m.id} description="Orçamentos, notas fiscais e fotos do serviço." />
      </div>

      {editing && <MaintenanceFormDialog maintenance={m} onClose={() => setEditing(false)} />}
      {target && <MaintenanceStatusDialog maintenance={m} to={target} onClose={() => setTarget(null)} />}
    </div>
  )
}
