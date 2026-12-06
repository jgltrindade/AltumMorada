import { useCompanyProfile } from '@/features/settings/hooks'
import { formatDocument } from '@/lib/brazil'
import { ArrowLeft, Ban, Banknote, Check, MinusCircle, Printer, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { toast } from 'sonner'
import { ConfirmDialog } from '@/components/feedback/ConfirmDialog'
import { ErrorState, LoadingBlock } from '@/components/feedback/States'
import { PageHeader } from '@/components/page/PageHeader'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Table, TableBody, TableCell, TableFooter, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { hasPermission, useSession } from '@/features/auth/hooks'
import { ReasonDialog } from '@/features/commercial/components/ReasonDialog'
import { TransferStatusBadge } from '@/features/rentals/components/badges'
import { DeductionDialog, MarkPaidDialog } from '@/features/rentals/components/TransferDialogs'
import { useTransfer, useTransferActions } from '@/features/rentals/hooks'
import { CHARGE_ITEM_TYPE_LABEL, DEDUCTION_TYPE_LABEL, formatCompetence, type TransferDetail } from '@/features/rentals/schemas'
import { errorMessage } from '@/lib/errors'
import { formatCurrency, formatDate, formatDateTime, formatPercent } from '@/lib/format'

export function TransferDetailPage() {
  const id = Number(useParams().id)
  const transfer = useTransfer(id)
  if (transfer.isPending) return <LoadingBlock rows={8} />
  if (transfer.error || !transfer.data) return <ErrorState error={transfer.error} onRetry={() => void transfer.refetch()} />
  return <TransferView t={transfer.data} />
}

/** Extrato do repasse: recebimentos que o compõem, taxa, deduções, beneficiário (dados mascarados) e baixa manual. */
function TransferView({ t }: { t: TransferDetail }) {
  const { data: me } = useSession()
  const canApprove = hasPermission(me, 'transfers.approve')
  const canPay = hasPermission(me, 'transfers.markPaid')
  const { approve, cancel, removeDeduction } = useTransferActions(t.id)
  const [dialog, setDialog] = useState<'deduction' | 'approve' | 'paid' | 'cancel' | null>(null)
  const editable = t.status === 'Calculado'

  const remove = async (deductionId: number) => {
    try {
      await removeDeduction.mutateAsync(deductionId)
      toast.success('Dedução removida.')
    } catch (e) {
      toast.error(errorMessage(e))
    }
  }

  const b = t.beneficiary
  return (
    <div className="animate-in fade-in duration-300">
      <Button variant="ghost" size="sm" className="mb-2 -ml-2 print:hidden" asChild>
        <Link to="/repasses">
          <ArrowLeft /> Repasses
        </Link>
      </Button>
      <CompanyPrintHeader />
      <PageHeader
        title={`Repasse ${t.code}`}
        description={
          <span className="flex flex-wrap items-center gap-2">
            <TransferStatusBadge status={t.status} />
            <span>
              {t.contractCode} · {t.propertyCode} · {t.propertyTitle} · recebimentos de {formatDate(t.periodStart)} a {formatDate(t.periodEnd)}
            </span>
          </span>
        }
        actions={
          <div className="flex flex-wrap gap-2 print:hidden">
            <Button variant="outline" onClick={() => window.print()}>
              <Printer /> Imprimir extrato
            </Button>
            {canApprove && (t.status === 'Calculado' || t.status === 'Aprovado') && (
              <Button variant="outline" onClick={() => setDialog('cancel')}>
                <Ban /> Cancelar
              </Button>
            )}
            {canApprove && editable && (
              <>
                <Button variant="outline" onClick={() => setDialog('deduction')}>
                  <MinusCircle /> Dedução
                </Button>
                <Button onClick={() => setDialog('approve')}>
                  <Check /> Aprovar
                </Button>
              </>
            )}
            {canPay && t.status === 'Aprovado' && (
              <Button onClick={() => setDialog('paid')}>
                <Banknote /> Registrar pagamento
              </Button>
            )}
          </div>
        }
      />

      {t.status === 'Cancelado' && (
        <p className="mb-4 rounded-lg border px-4 py-3 text-sm">
          Cancelado em {t.cancelledAt ? formatDateTime(t.cancelledAt) : '—'}
          {t.cancelReason ? ` · ${t.cancelReason}` : ''}. Os recebimentos voltaram a ficar disponíveis para novo cálculo.
        </p>
      )}

      <div className="grid gap-4 lg:grid-cols-3">
        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle className="text-base">Recebimentos</CardTitle>
          </CardHeader>
          <CardContent>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Item</TableHead>
                  <TableHead className="hidden sm:table-cell">Pago em</TableHead>
                  <TableHead className="hidden sm:table-cell text-right">Cota</TableHead>
                  <TableHead className="text-right">Bruto</TableHead>
                  <TableHead className="text-right">Taxa</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {t.items.map((i) => (
                  <TableRow key={i.id}>
                    <TableCell>
                      <Link to={`/cobrancas/${i.chargeId}`} className="font-medium hover:underline print:no-underline">
                        {i.itemDescription}
                      </Link>
                      <div className="text-xs text-muted-foreground">
                        {CHARGE_ITEM_TYPE_LABEL[i.itemType]} · competência {formatCompetence(i.competence)}
                      </div>
                    </TableCell>
                    <TableCell className="hidden sm:table-cell">{formatDate(i.paymentDate)}</TableCell>
                    <TableCell className="hidden text-right tabular-nums sm:table-cell">{formatPercent(i.sharePercent)}</TableCell>
                    <TableCell className="text-right tabular-nums">{formatCurrency(i.grossAmount)}</TableCell>
                    <TableCell className="text-right tabular-nums">−{formatCurrency(i.adminFeeAmount)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
              <TableFooter>
                <TableRow>
                  <TableCell className="font-medium">Subtotal</TableCell>
                  <TableCell className="hidden sm:table-cell" />
                  <TableCell className="hidden sm:table-cell" />
                  <TableCell className="text-right font-medium tabular-nums">{formatCurrency(t.grossAmount)}</TableCell>
                  <TableCell className="text-right font-medium tabular-nums">−{formatCurrency(t.adminFeeAmount)}</TableCell>
                </TableRow>
              </TableFooter>
            </Table>
          </CardContent>
        </Card>

        <div className="space-y-4">
          <Card>
            <CardHeader>
              <CardTitle className="text-base">Resumo</CardTitle>
            </CardHeader>
            <CardContent>
              <dl className="space-y-2 text-sm">
                <Row label="Bruto recebido" value={formatCurrency(t.grossAmount)} />
                <Row label="Taxa de administração" value={`−${formatCurrency(t.adminFeeAmount)}`} />
                <Row label="Deduções" value={`−${formatCurrency(t.deductionsAmount)}`} />
                <div className="border-t pt-2">
                  <Row label="Líquido a repassar" value={formatCurrency(t.netAmount)} strong />
                </div>
              </dl>
              <div className="mt-3 space-y-1 text-xs text-muted-foreground">
                {t.approvedByName && t.approvedAt && (
                  <p>
                    Aprovado por {t.approvedByName} em {formatDateTime(t.approvedAt)}
                  </p>
                )}
                {t.paidAt && (
                  <p className="text-success">
                    Pago em {formatDate(t.paidAt)}
                    {t.paymentReference ? ` · ref. ${t.paymentReference}` : ''}
                  </p>
                )}
                <p>Calculado em {formatDateTime(t.createdAt)}</p>
              </div>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle className="text-base">Beneficiário</CardTitle>
            </CardHeader>
            <CardContent className="space-y-1 text-sm">
              <p className="font-medium">{b.name}</p>
              <p className="text-muted-foreground">{b.documentMasked}</p>
              {(b.bankName || b.bankAccountMasked) && (
                <p>
                  {[b.bankName, b.bankBranch && `ag. ${b.bankBranch}`, b.bankAccountMasked && `conta ${b.bankAccountMasked}`, b.bankAccountType].filter(Boolean).join(' · ')}
                </p>
              )}
              {b.pixKeyMasked && <p>Pix {b.pixKeyMasked}</p>}
              <p className="pt-1 text-xs text-muted-foreground">Dados registrados no cálculo, exibidos parcialmente.</p>
            </CardContent>
          </Card>
        </div>

        <Card className="lg:col-span-2">
          <CardHeader>
            <CardTitle className="text-base">Deduções</CardTitle>
          </CardHeader>
          <CardContent>
            {t.deductions.length === 0 ? (
              <p className="text-sm text-muted-foreground">Nenhuma dedução lançada.</p>
            ) : (
              <ul className="divide-y rounded-md border">
                {t.deductions.map((d) => (
                  <li key={d.id} className="flex flex-wrap items-center gap-3 px-3 py-2 text-sm">
                    <span className="min-w-0 flex-1">
                      <span className="block font-medium">{d.description}</span>
                      <span className="text-xs text-muted-foreground">
                        {DEDUCTION_TYPE_LABEL[d.type]}
                        {d.maintenanceCode && d.maintenanceRequestId ? (
                          <>
                            {' · '}
                            <Link to={`/manutencoes/${d.maintenanceRequestId}`} className="hover:underline">
                              {d.maintenanceCode}
                            </Link>
                          </>
                        ) : null}
                        {` · ${d.authorizedByName} em ${formatDateTime(d.authorizedAt)}`}
                      </span>
                    </span>
                    <span className="tabular-nums">−{formatCurrency(d.amount)}</span>
                    {canApprove && editable && (
                      <Button variant="ghost" size="icon" className="size-8 print:hidden" onClick={() => void remove(d.id)} disabled={removeDeduction.isPending} aria-label={`Remover ${d.description}`}>
                        <Trash2 />
                      </Button>
                    )}
                  </li>
                ))}
              </ul>
            )}
          </CardContent>
        </Card>
      </div>

      {dialog === 'deduction' && <DeductionDialog transfer={t} onClose={() => setDialog(null)} />}
      {dialog === 'paid' && <MarkPaidDialog transfer={t} onClose={() => setDialog(null)} />}
      <ConfirmDialog
        open={dialog === 'approve'}
        onOpenChange={(o) => !o && setDialog(null)}
        title={`Aprovar ${t.code}?`}
        description={`Líquido de ${formatCurrency(t.netAmount)} para ${b.name}. Após aprovado, deduções não podem mais ser alteradas.`}
        confirmLabel="Aprovar repasse"
        onConfirm={async () => {
          await approve.mutateAsync(t.version)
          toast.success(`Repasse ${t.code} aprovado.`)
        }}
      />
      <ReasonDialog
        open={dialog === 'cancel'}
        onOpenChange={(o) => !o && setDialog(null)}
        title={`Cancelar ${t.code}`}
        description="O repasse fica registrado como cancelado e os recebimentos voltam a ficar disponíveis para novo cálculo."
        label="Motivo"
        required
        confirmLabel="Cancelar repasse"
        destructive
        onConfirm={async (text) => {
          await cancel.mutateAsync({ reason: text ?? '', version: t.version })
          toast.success('Repasse cancelado.')
        }}
      />
    </div>
  )
}

function Row({ label, value, strong = false }: { label: string; value: string; strong?: boolean }) {
  return (
    <div className="flex justify-between gap-2">
      <dt className={strong ? 'font-medium' : 'text-muted-foreground'}>{label}</dt>
      <dd className={`tabular-nums ${strong ? 'text-base font-semibold' : ''}`}>{value}</dd>
    </div>
  )
}

/** Cabeçalho institucional só na impressão do extrato (dados de Configurações > Dados da empresa). */
function CompanyPrintHeader() {
  const company = useCompanyProfile()
  if (!company.data) return null
  const c = company.data
  const line = [c.cnpj ? `CNPJ ${formatDocument(c.cnpj)}` : null, c.creci ? `CRECI ${c.creci}` : null, c.phone, c.email].filter(Boolean).join(' · ')
  return (
    <div className="mb-4 hidden border-b pb-3 print:block">
      <div className="text-lg font-semibold">{c.legalName ?? c.name}</div>
      {line && <div className="text-xs">{line}</div>}
      {c.address && <div className="text-xs">{c.address}</div>}
    </div>
  )
}
