import { ArrowLeft, Ban, Banknote, ListPlus, Undo2 } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { toast } from 'sonner'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { ChargeStatusBadge } from '@/features/rentals/components/badges'
import { ChargeItemDialog, PaymentDialog } from '@/features/rentals/components/ChargeDialogs'
import { useCancelCharge, useCharge, useReversePayment } from '@/features/rentals/hooks'
import {
  CHARGE_BENEFICIARY_LABEL,
  CHARGE_ITEM_TYPE_LABEL,
  formatCompetence,
  isOpenCharge,
  RENTAL_PAYMENT_METHOD_LABEL,
  type ChargeDetail,
  type Payment,
} from '@/features/rentals/schemas'
import { formatCurrency, formatDate, formatDateTime } from '@/lib/format'

export function ChargeDetailPage() {
  const id = Number(useParams().id)
  const charge = useCharge(id)
  if (charge.isPending) return <LoadingBlock rows={8} />
  if (charge.error || !charge.data) return <ErrorState error={charge.error} onRetry={() => void charge.refetch()} />
  return <ChargeView c={charge.data} />
}

function ChargeView({ c }: { c: ChargeDetail }) {
  const { data: me } = useSession()
  const canPay = hasPermission(me, 'rentals.payments.register')
  const canReverse = hasPermission(me, 'rentals.payments.reverse')
  const canCancel = hasPermission(me, 'rentals.charges.cancel')
  const canAddItem = hasPermission(me, 'rentals.charges.generate')
  const cancel = useCancelCharge(c.id)
  const reverse = useReversePayment(c.id)
  const [dialog, setDialog] = useState<'pay' | 'item' | 'cancel' | null>(null)
  const [reversing, setReversing] = useState<Payment | null>(null)
  const open = isOpenCharge(c.status)
  const reversedIds = new Set(c.payments.filter((p) => p.kind === 'Estorno').map((p) => p.reversesPaymentId))

  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2" asChild>
        <Link to="/cobrancas">
          <ArrowLeft /> Cobranças
        </Link>
      </Button>
      <PageHeader
        title={`${c.contractCode} · ${formatCompetence(c.competence)}`}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <ChargeStatusBadge status={c.status} overdue={c.isOverdue} />
            <span>
              {c.propertyCode} · {c.tenantName ?? '—'} · vence {formatDate(c.dueDate)}
              {c.isOverdue && <span className="text-destructive"> · {c.daysOverdue} dia(s) de atraso</span>}
            </span>
          </span>
        }
        actions={
          open && (
            <>
              {canCancel && c.paidAmount === 0 && (
                <Button variant="outline" onClick={() => setDialog('cancel')}>
                  <Ban /> Cancelar
                </Button>
              )}
              {canAddItem && (
                <Button variant="outline" onClick={() => setDialog('item')}>
                  <ListPlus /> Lançar item
                </Button>
              )}
              {canPay && (
                <Button onClick={() => setDialog('pay')}>
                  <Banknote /> Registrar pagamento
                </Button>
              )}
            </>
          )
        }
      />

      {c.status === 'Cancelada' && (
        <p className="mb-4 rounded-lg border px-4 py-3 text-sm">
          Cancelada em {c.cancelledAt ? formatDateTime(c.cancelledAt) : '—'}
          {c.cancelReason ? ` · ${c.cancelReason}` : ''}
        </p>
      )}

      <div className="mb-4 grid gap-3 sm:grid-cols-3">
        <Stat label="Total" value={formatCurrency(c.totalAmount)} />
        <Stat label="Pago" value={formatCurrency(c.paidAmount)} tone={c.paidAmount > 0 ? 'positive' : undefined} />
        <Stat label="Saldo" value={formatCurrency(c.balance)} tone={c.isOverdue ? 'alert' : undefined} />
      </div>

      <div className="grid gap-4 lg:grid-cols-[minmax(0,3fr)_minmax(0,2fr)]">
        <Card>
          <CardHeader>
            <CardTitle className="text-base">Itens</CardTitle>
          </CardHeader>
          <CardContent>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Item</TableHead>
                  <TableHead className="hidden xl:table-cell">Destino</TableHead>
                  <TableHead className="text-right">Valor</TableHead>
                  <TableHead className="text-right">Quitado</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {c.items.map((i) => (
                  <TableRow key={i.id}>
                    <TableCell className="whitespace-normal">
                      <div className="font-medium">{i.description}</div>
                      <div className="text-xs text-muted-foreground">
                        {CHARGE_ITEM_TYPE_LABEL[i.type]}
                        {i.adminFeeApplies ? ' · com taxa de administração' : ''}
                        <span className="xl:hidden"> · {CHARGE_BENEFICIARY_LABEL[i.beneficiary]}</span>
                      </div>
                    </TableCell>
                    <TableCell className="hidden xl:table-cell">{CHARGE_BENEFICIARY_LABEL[i.beneficiary]}</TableCell>
                    <TableCell className="text-right tabular-nums">{formatCurrency(i.amount)}</TableCell>
                    <TableCell className="text-right tabular-nums">{formatCurrency(i.allocated)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
              <TableFooter>
                <TableRow>
                  <TableCell className="font-medium">Total</TableCell>
                  <TableCell className="hidden xl:table-cell" />
                  <TableCell className="text-right font-medium tabular-nums">{formatCurrency(c.totalAmount)}</TableCell>
                  <TableCell className="text-right font-medium tabular-nums">{formatCurrency(c.paidAmount)}</TableCell>
                </TableRow>
              </TableFooter>
            </Table>
            <p className="mt-3 text-xs text-muted-foreground">
              Multa {c.lateFeePercent.toLocaleString('pt-BR')}% · juros {c.interestPercentMonthly.toLocaleString('pt-BR')}% a.m.
              {c.interestAccruedUntil ? ` · juros lançados até ${formatDate(c.interestAccruedUntil)}` : ''} · emitida em {formatDateTime(c.issuedAt)}
            </p>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle className="text-base">Pagamentos</CardTitle>
          </CardHeader>
          <CardContent>
            {c.payments.length === 0 ? (
              <p className="text-sm text-muted-foreground">Nenhum pagamento registrado.</p>
            ) : (
              <ul className="space-y-2">
                {c.payments.map((p) => (
                  <li key={p.id} className="rounded-md border px-3 py-2 text-sm">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className={`font-medium tabular-nums ${p.kind === 'Estorno' ? 'text-destructive' : ''}`}>
                        {p.kind === 'Estorno' ? '−' : ''}
                        {formatCurrency(p.amount)}
                      </span>
                      <span className="text-muted-foreground">
                        {formatDate(p.paymentDate)} · {RENTAL_PAYMENT_METHOD_LABEL[p.method]}
                      </span>
                      {p.kind === 'Estorno' && <Badge className="bg-destructive/10 text-destructive">Estorno</Badge>}
                      {p.reversed && <Badge className="bg-muted text-muted-foreground">Estornado</Badge>}
                      {p.transferred && <Badge className="bg-primary/10 text-primary">Em repasse</Badge>}
                      {p.lateChargesWaived && <Badge className="bg-warning/15 text-foreground">Encargos dispensados</Badge>}
                      {canReverse && p.kind === 'Pagamento' && !p.reversed && !reversedIds.has(p.id) && (
                        <Button
                          variant="ghost"
                          size="sm"
                          className="ml-auto h-7 text-destructive"
                          onClick={() => setReversing(p)}
                          disabled={p.transferred}
                          title={p.transferred ? 'Pagamento incluído em repasse ativo: cancele o repasse antes.' : undefined}
                        >
                          <Undo2 /> Estornar
                        </Button>
                      )}
                    </div>
                    {p.allocations.length > 0 && (
                      <div className="mt-1 text-xs text-muted-foreground">{p.allocations.map((a) => `${a.itemDescription} ${formatCurrency(a.amount)}`).join(' · ')}</div>
                    )}
                    <div className="mt-1 text-xs text-muted-foreground">
                      {p.reference ? `Ref. ${p.reference} · ` : ''}
                      {p.reversalReason ?? p.waiverReason ?? p.notes ?? ''}
                      {(p.reference || p.reversalReason || p.waiverReason || p.notes) && ' · '}
                      {p.createdByName ?? 'Sistema'} em {formatDateTime(p.createdAt)}
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </CardContent>
        </Card>
      </div>

      {dialog === 'pay' && <PaymentDialog charge={c} canWaive={canReverse} onClose={() => setDialog(null)} />}
      {dialog === 'item' && <ChargeItemDialog charge={c} onClose={() => setDialog(null)} />}
      <ReasonDialog
        open={dialog === 'cancel'}
        onOpenChange={(o) => !o && setDialog(null)}
        title="Cancelar cobrança"
        description="A cobrança fica registrada como cancelada (não é apagada). Só é possível sem pagamentos."
        label="Motivo"
        required
        confirmLabel="Cancelar cobrança"
        destructive
        onConfirm={async (text) => {
          await cancel.mutateAsync({ reason: text ?? '', version: c.version })
          toast.success('Cobrança cancelada.')
        }}
      />
      <ReasonDialog
        open={reversing !== null}
        onOpenChange={(o) => !o && setReversing(null)}
        title={`Estornar ${reversing ? formatCurrency(reversing.amount) : ''}`}
        description="O estorno gera um lançamento negativo vinculado ao pagamento original e reabre o saldo."
        label="Motivo do estorno"
        required
        confirmLabel="Estornar pagamento"
        destructive
        onConfirm={async (text) => {
          if (!reversing) return
          await reverse.mutateAsync({ paymentId: reversing.id, reason: text ?? '' })
          toast.success('Pagamento estornado.')
        }}
      />
    </div>
  )
}

function Stat({ label, value, tone }: { label: string; value: string; tone?: 'positive' | 'alert' }) {
  return (
    <div className="rounded-lg border bg-card px-4 py-3">
      <div className="text-xs text-muted-foreground">{label}</div>
      <div className={`text-xl font-semibold tabular-nums ${tone === 'positive' ? 'text-success' : tone === 'alert' ? 'text-destructive' : ''}`}>{value}</div>
    </div>
  )
}
