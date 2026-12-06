import { CalendarClock, MoreHorizontal } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { toast } from 'sonner'
import { Button } from '@/components/ui/button'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { useNow } from '@/hooks/use-now'
import { errorMessage } from '@/lib/errors'
import { formatDateTime } from '@/lib/format'
import { useChangeVisitStatus } from '../hooks'
import { isActiveVisit, VISIT_STATUS_LABEL, visitTransitions, type Visit, type VisitStatus } from '../schemas'
import { VisitStatusBadge } from './badges'
import { ReasonDialog } from './ReasonDialog'
import { VisitFormDialog } from './VisitFormDialog'

const timeFormatter = new Intl.DateTimeFormat('pt-BR', { timeZone: 'America/Sao_Paulo', hour: '2-digit', minute: '2-digit' })

/** Visitas com ações (situação, reagendamento). Realizada/Não compareceu registram resultado. */
export function VisitList({ visits, canWrite, seesAll, showNegotiation = true }: { visits: Visit[]; canWrite: boolean; seesAll: boolean; showNegotiation?: boolean }) {
  const change = useChangeVisitStatus()
  const now = useNow(60_000)
  const [editing, setEditing] = useState<Visit | null>(null)
  const [closing, setClosing] = useState<{ visit: Visit; status: VisitStatus } | null>(null)

  const run = async (visit: Visit, status: VisitStatus, result: string | null) => {
    await change.mutateAsync({ id: visit.id, status, result, feedback: null, version: visit.version })
    toast.success(`Visita: ${VISIT_STATUS_LABEL[status].toLowerCase()}.`)
  }

  return (
    <>
      <ul className="divide-y rounded-lg border bg-card">
        {visits.map((v) => (
          <li key={v.id} className="flex flex-wrap items-start gap-3 px-4 py-3">
            <CalendarClock className="mt-0.5 size-4 shrink-0 text-muted-foreground" />
            <div className="min-w-0 flex-1 space-y-0.5">
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-medium">
                  {formatDateTime(v.scheduledStart)} – {timeFormatter.format(new Date(v.scheduledEnd))}
                </span>
                <VisitStatusBadge status={v.status} />
              </div>
              <div className="text-sm">
                <span className="font-medium">{v.propertyCode}</span> · {v.propertyTitle}
                {v.propertyAddress && <span className="text-muted-foreground"> — {v.propertyAddress}</span>}
              </div>
              <div className="text-xs text-muted-foreground">
                Cliente: {v.clientName} · Corretor: {v.brokerName}
                {showNegotiation && v.negotiationId && v.negotiationCode && (
                  <>
                    {' · '}
                    <Link to={`/negociacoes/${v.negotiationId}`} className="underline">
                      {v.negotiationCode}
                    </Link>
                  </>
                )}
              </div>
              {(v.result || v.notes) && <p className="text-sm text-muted-foreground">{v.result ?? v.notes}</p>}
            </div>
            {canWrite && isActiveVisit(v.status) && (
              <DropdownMenu>
                <DropdownMenuTrigger asChild>
                  <Button variant="ghost" size="icon-sm" aria-label={`Ações da visita de ${formatDateTime(v.scheduledStart)}`} disabled={change.isPending}>
                    <MoreHorizontal />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" className="w-48">
                  <DropdownMenuItem onSelect={() => setEditing(v)}>Reagendar</DropdownMenuItem>
                  <DropdownMenuSeparator />
                  <DropdownMenuLabel>Marcar como</DropdownMenuLabel>
                  {visitTransitions(v.status, new Date(v.scheduledStart).getTime() <= now).map((s) => (
                    <DropdownMenuItem
                      key={s}
                      variant={s === 'Cancelada' ? 'destructive' : 'default'}
                      onSelect={() => (s === 'Confirmada' ? void run(v, s, null).catch((e: unknown) => toast.error(errorMessage(e))) : setClosing({ visit: v, status: s }))}
                    >
                      {VISIT_STATUS_LABEL[s]}
                    </DropdownMenuItem>
                  ))}
                </DropdownMenuContent>
              </DropdownMenu>
            )}
          </li>
        ))}
      </ul>
      {editing && <VisitFormDialog visit={editing} seesAll={seesAll} onClose={() => setEditing(null)} />}
      <ReasonDialog
        open={closing !== null}
        onOpenChange={(o) => !o && setClosing(null)}
        title={closing ? `Marcar visita como ${VISIT_STATUS_LABEL[closing.status].toLowerCase()}?` : ''}
        label={closing?.status === 'Realizada' ? 'Resultado (impressões do cliente)' : 'Observação'}
        confirmLabel="Confirmar"
        destructive={closing?.status === 'Cancelada'}
        onConfirm={async (text) => {
          if (closing) await run(closing.visit, closing.status, text)
        }}
      />
    </>
  )
}
