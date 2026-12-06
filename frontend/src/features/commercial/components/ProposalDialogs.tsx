import { zodResolver } from '@hookform/resolvers/zod'
import { AlertCircle, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { Controller, useForm } from 'react-hook-form'
import { toast } from 'sonner'
import { fieldA11y } from '@/components/form/field-a11y'
import { FormField } from '@/components/form/FormField'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { decimalToInput, parseDecimal, toOptionalNumber } from '@/lib/brazil'
import { errorMessage } from '@/lib/errors'
import { formatCurrency } from '@/lib/format'
import { useChangeProposalStatus, useSaveProposal } from '../hooks'
import {
  addDays,
  PAYMENT_METHOD_LABEL,
  paymentMethodSchema,
  PROPOSAL_STATUS_LABEL,
  proposalFormSchema,
  proposalTransitionAcceptsAmount,
  todaySaoPaulo,
  type Proposal,
  type ProposalFormValues,
  type ProposalStatus,
} from '../schemas'

/** Nova proposta ou edição de rascunho. */
export function ProposalFormDialog({ negotiationId, proposal, onClose }: { negotiationId: number; proposal: Proposal | null; onClose: () => void }) {
  const today = todaySaoPaulo()
  const form = useForm<ProposalFormValues>({
    resolver: zodResolver(proposalFormSchema),
    defaultValues: proposal
      ? { amount: decimalToInput(proposal.amount), paymentMethod: proposal.paymentMethod, validUntil: proposal.validUntil, conditions: proposal.conditions ?? '' }
      : { amount: '', paymentMethod: 'Financiamento', validUntil: addDays(today, 7), conditions: '' },
  })
  const { errors, isSubmitting } = form.formState
  const [send, setSend] = useState(true)
  const [error, setError] = useState<string | null>(null)
  const save = useSaveProposal(negotiationId)

  const onSubmit = form.handleSubmit(async (v) => {
    setError(null)
    if (v.validUntil < today) {
      form.setError('validUntil', { message: 'A validade não pode estar no passado.' })
      return
    }
    try {
      await save.mutateAsync({
        proposalId: proposal?.id ?? null,
        body: { amount: toOptionalNumber(v.amount) ?? 0, paymentMethod: v.paymentMethod, validUntil: v.validUntil, conditions: v.conditions.trim() || null, send: !proposal && send },
        version: proposal?.version,
      })
      toast.success(proposal ? 'Rascunho atualizado.' : send ? 'Proposta registrada como enviada.' : 'Rascunho de proposta salvo.')
      onClose()
    } catch (e) {
      setError(errorMessage(e))
    }
  })

  return (
    <Dialog open onOpenChange={(o) => !o && !isSubmitting && onClose()}>
      <DialogContent className="sm:max-w-lg">
        <DialogHeader>
          <DialogTitle>{proposal ? 'Editar rascunho' : 'Nova proposta'}</DialogTitle>
          <DialogDescription>Vencida a validade, a proposta passa a Expirada e não pode mais ser aceita.</DialogDescription>
        </DialogHeader>
        <form onSubmit={onSubmit} noValidate className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField id="prop-amount" label="Valor (R$)" required error={errors.amount?.message}>
              <Input inputMode="decimal" autoComplete="off" autoFocus {...fieldA11y('prop-amount', errors.amount?.message)} {...form.register('amount')} />
            </FormField>
            <FormField id="prop-valid" label="Válida até" required error={errors.validUntil?.message}>
              <Input type="date" min={today} {...fieldA11y('prop-valid', errors.validUntil?.message)} {...form.register('validUntil')} />
            </FormField>
          </div>
          <FormField id="prop-method" label="Forma de pagamento">
            <Controller
              control={form.control}
              name="paymentMethod"
              render={({ field }) => (
                <Select value={field.value} onValueChange={field.onChange}>
                  <SelectTrigger className="w-full" id="prop-method">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {paymentMethodSchema.options.map((m) => (
                      <SelectItem key={m} value={m}>
                        {PAYMENT_METHOD_LABEL[m]}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              )}
            />
          </FormField>
          <FormField id="prop-conditions" label="Condições" error={errors.conditions?.message}>
            <Textarea rows={3} placeholder="Entrada, prazos, itens incluídos…" {...fieldA11y('prop-conditions', errors.conditions?.message)} {...form.register('conditions')} />
          </FormField>
          {!proposal && (
            <div className="flex items-center gap-2">
              <Checkbox id="prop-send" checked={send} onCheckedChange={(c) => setSend(c === true)} />
              <Label htmlFor="prop-send" className="font-normal">
                Registrar como enviada ao proprietário
              </Label>
            </div>
          )}
          <DialogFooter>
            <Button type="button" variant="outline" onClick={onClose} disabled={isSubmitting}>
              Cancelar
            </Button>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting && <Loader2 className="animate-spin" />}
              {proposal ? 'Salvar' : 'Registrar proposta'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}

/** Mudança de situação da proposta, com comentário e (contraproposta/reenvio) novo valor opcional. */
export function ProposalStatusDialog({
  negotiationId,
  proposal,
  status,
  onClose,
}: {
  negotiationId: number
  proposal: Proposal
  status: ProposalStatus
  onClose: () => void
}) {
  const change = useChangeProposalStatus(negotiationId)
  const [amount, setAmount] = useState('')
  const [comment, setComment] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [amountError, setAmountError] = useState<string | null>(null)
  const withAmount = proposalTransitionAcceptsAmount(status)

  const submit = async () => {
    setError(null)
    const parsed = parseDecimal(amount)
    if (withAmount && parsed !== null && (Number.isNaN(parsed) || parsed <= 0)) return setAmountError('Informe um valor maior que zero.')
    try {
      await change.mutateAsync({
        proposalId: proposal.id,
        status,
        amount: withAmount ? toOptionalNumber(amount) : null,
        comment: comment.trim() || null,
        version: proposal.version,
      })
      toast.success(`Proposta: ${PROPOSAL_STATUS_LABEL[status].toLowerCase()}.`)
      onClose()
    } catch (e) {
      setError(errorMessage(e))
    }
  }

  const description: Partial<Record<ProposalStatus, string>> = {
    Aceita: 'As demais propostas em aberto desta negociação serão recusadas automaticamente.',
    ContraProposta: 'Registre o valor pedido pelo proprietário, se houver.',
    Enviada: 'Reenvio ao proprietário; informe novo valor se o cliente mudou a oferta.',
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !change.isPending && onClose()}>
      <DialogContent className="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>
            {PROPOSAL_STATUS_LABEL[status]} — proposta de {formatCurrency(proposal.amount)}
          </DialogTitle>
          {description[status] && <DialogDescription>{description[status]}</DialogDescription>}
        </DialogHeader>
        <div className="space-y-4">
          {error && (
            <Alert variant="destructive">
              <AlertCircle />
              <AlertDescription>{error}</AlertDescription>
            </Alert>
          )}
          {withAmount && (
            <FormField id="ps-amount" label="Novo valor (R$)" error={amountError ?? undefined} hint="Vazio mantém o valor atual.">
              <Input
                id="ps-amount"
                inputMode="decimal"
                autoComplete="off"
                autoFocus
                value={amount}
                aria-invalid={amountError ? true : undefined}
                aria-describedby={amountError ? 'ps-amount-error' : 'ps-amount-hint'}
                onChange={(e) => {
                  setAmount(e.target.value)
                  setAmountError(null)
                }}
              />
            </FormField>
          )}
          <FormField id="ps-comment" label="Comentário">
            <Textarea id="ps-comment" rows={3} maxLength={500} value={comment} onChange={(e) => setComment(e.target.value)} />
          </FormField>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={change.isPending}>
            Cancelar
          </Button>
          <Button variant={status === 'Recusada' || status === 'Cancelada' ? 'destructive' : 'default'} onClick={() => void submit()} disabled={change.isPending}>
            {change.isPending && <Loader2 className="animate-spin" />}
            Confirmar
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
