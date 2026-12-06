import { useState } from 'react'
import { toast } from 'sonner'
import { SearchInput } from '@/components/data/SearchInput'
import { FormField } from '@/components/form/FormField'
import { fieldA11y } from '@/components/form/field-a11y'
import { Input } from '@/components/ui/input'
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { Textarea } from '@/components/ui/textarea'
import { PickerList } from '@/features/commercial/components/Pickers'
import { useProperties } from '@/features/properties/hooks'
import { useDebouncedValue } from '@/hooks/use-debounced-value'
import { formatCurrency } from '@/lib/format'
import { useChangeMaintenanceStatus, useContracts, useSaveMaintenance } from '../hooks'
import {
  CONTRACT_STATUS_LABEL,
  MAINTENANCE_CHARGE_TO_LABEL,
  MAINTENANCE_PRIORITIES,
  MAINTENANCE_PRIORITY_LABEL,
  MAINTENANCE_REQUESTER_LABEL,
  MAINTENANCE_REQUESTERS,
  MAINTENANCE_STATUS_LABEL,
  maintenanceNeedsCost,
  maintenanceChargeToSchema,
  type MaintenanceChargeTo,
  type MaintenanceDetail,
  type MaintenancePriority,
  type MaintenanceRequester,
  type MaintenanceStatus,
} from '../schemas'
import { readMoney } from '../forms'
import { FormDialog } from './FormDialog'

interface Origin {
  propertyId: number
  contractId: number | null
  label: string
}

function ContractOriginPicker({ selected, onSelect }: { selected: Origin | null; onSelect: (o: Origin) => void }) {
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search)
  const contracts = useContracts({ search: debounced, status: null, page: 1, pageSize: 20 })
  return (
    <div className="space-y-2">
      <SearchInput value={search} onChange={setSearch} placeholder="Contrato, imóvel ou parte" label="Buscar contrato" />
      <PickerList
        label="Contratos"
        items={contracts.data?.items}
        isPending={contracts.isPending}
        error={contracts.error}
        emptyText="Nenhum contrato encontrado."
        selectedId={selected?.contractId ?? null}
        getId={(c) => c.id}
        onSelect={(c) => onSelect({ propertyId: c.propertyId, contractId: c.id, label: `${c.code} · ${c.propertyCode}` })}
        render={(c) => (
          <>
            <span className="block truncate font-medium">
              {c.code} · {c.propertyCode}
            </span>
            <span className="block truncate text-xs text-muted-foreground">
              {CONTRACT_STATUS_LABEL[c.status]} · {c.tenantName ?? '—'}
            </span>
          </>
        )}
      />
    </div>
  )
}

function PropertyOriginPicker({ selected, onSelect }: { selected: Origin | null; onSelect: (o: Origin) => void }) {
  const [search, setSearch] = useState('')
  const debounced = useDebouncedValue(search)
  const properties = useProperties({ search: debounced, status: null, type: null, purpose: null, page: 1, pageSize: 20 })
  return (
    <div className="space-y-2">
      <SearchInput value={search} onChange={setSearch} placeholder="Código, título, bairro ou cidade" label="Buscar imóvel" />
      <PickerList
        label="Imóveis"
        items={properties.data?.items}
        isPending={properties.isPending}
        error={properties.error}
        emptyText="Nenhum imóvel encontrado."
        selectedId={selected && selected.contractId === null ? selected.propertyId : null}
        getId={(p) => p.id}
        onSelect={(p) => onSelect({ propertyId: p.id, contractId: null, label: `${p.code} · ${p.title}` })}
        render={(p) => (
          <>
            <span className="block truncate font-medium">
              {p.code} · {p.title}
            </span>
            <span className="block truncate text-xs text-muted-foreground">{[p.district, p.city].filter(Boolean).join(', ') || '—'}</span>
          </>
        )}
      />
    </div>
  )
}

/** Abertura (vinculada a contrato ou só ao imóvel) e edição dos dados descritivos de uma manutenção. */
export function MaintenanceFormDialog({ maintenance, onClose, onSaved }: { maintenance: MaintenanceDetail | null; onClose: () => void; onSaved?: (m: MaintenanceDetail) => void }) {
  const save = useSaveMaintenance()
  const [mode, setMode] = useState<'contract' | 'property'>('contract')
  const [origin, setOrigin] = useState<Origin | null>(
    maintenance ? { propertyId: maintenance.propertyId, contractId: maintenance.contractId, label: maintenance.contractCode ?? maintenance.propertyCode } : null,
  )
  const [requestedByType, setRequestedByType] = useState<MaintenanceRequester>(maintenance?.requestedByType ?? 'Locatario')
  const [requesterName, setRequesterName] = useState(maintenance?.requesterName ?? '')
  const [title, setTitle] = useState(maintenance?.title ?? '')
  const [description, setDescription] = useState(maintenance?.description ?? '')
  const [priority, setPriority] = useState<MaintenancePriority>(maintenance?.priority ?? 'Media')
  const [errors, setErrors] = useState<Record<string, string>>({})

  return (
    <FormDialog
      title={maintenance ? `Editar ${maintenance.code}` : 'Nova manutenção'}
      description={maintenance ? `${maintenance.propertyCode}${maintenance.contractCode ? ` · ${maintenance.contractCode}` : ''}` : 'Solicitações de reparo do imóvel, com custo e responsável pelo pagamento.'}
      submitLabel={maintenance ? 'Salvar' : 'Registrar manutenção'}
      wide
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        if (!origin) e.origin = 'Escolha o contrato ou o imóvel.'
        if (!requesterName.trim()) e.requesterName = 'Informe o solicitante.'
        if (!title.trim()) e.title = 'Informe o título.'
        if (!description.trim()) e.description = 'Descreva o problema.'
        setErrors(e)
        if (Object.keys(e).length || !origin) return false
        const saved = await save.mutateAsync({
          id: maintenance?.id ?? null,
          body: {
            propertyId: origin.propertyId,
            contractId: origin.contractId,
            requestedByType,
            requesterName: requesterName.trim(),
            title: title.trim(),
            description: description.trim(),
            priority,
            responsibleUserId: maintenance?.responsibleUserId ?? null,
            version: maintenance?.version ?? null,
          },
        })
        toast.success(maintenance ? 'Manutenção atualizada.' : `Manutenção ${saved.code} registrada.`)
        onSaved?.(saved)
      }}
    >
      {!maintenance && (
        <fieldset className="space-y-2">
          <div className="flex items-center justify-between gap-2">
            <legend className="text-sm font-medium">
              Origem <span className="text-destructive">*</span> {origin && <span className="font-normal text-muted-foreground">· {origin.label}</span>}
            </legend>
            <Select
              value={mode}
              onValueChange={(v) => {
                setMode(v as typeof mode)
                setOrigin(null)
              }}
            >
              <SelectTrigger size="sm" className="w-44" aria-label="Tipo de origem">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="contract">Contrato de locação</SelectItem>
                <SelectItem value="property">Somente imóvel</SelectItem>
              </SelectContent>
            </Select>
          </div>
          {mode === 'contract' ? <ContractOriginPicker selected={origin} onSelect={setOrigin} /> : <PropertyOriginPicker selected={origin} onSelect={setOrigin} />}
          {errors.origin && <p className="text-sm text-destructive">{errors.origin}</p>}
        </fieldset>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        <FormField id="mn-req-type" label="Solicitado por" required>
          <Select value={requestedByType} onValueChange={(v) => setRequestedByType(v as MaintenanceRequester)}>
            <SelectTrigger id="mn-req-type" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {MAINTENANCE_REQUESTERS.map((r) => (
                <SelectItem key={r} value={r}>
                  {MAINTENANCE_REQUESTER_LABEL[r]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
        <FormField id="mn-req-name" label="Nome do solicitante" required error={errors.requesterName}>
          <Input maxLength={150} value={requesterName} onChange={(e) => setRequesterName(e.target.value)} {...fieldA11y('mn-req-name', errors.requesterName)} />
        </FormField>
        <FormField id="mn-title" label="Título" required error={errors.title}>
          <Input maxLength={150} value={title} onChange={(e) => setTitle(e.target.value)} {...fieldA11y('mn-title', errors.title)} />
        </FormField>
        <FormField id="mn-priority" label="Prioridade" required>
          <Select value={priority} onValueChange={(v) => setPriority(v as MaintenancePriority)}>
            <SelectTrigger id="mn-priority" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {MAINTENANCE_PRIORITIES.map((p) => (
                <SelectItem key={p} value={p}>
                  {MAINTENANCE_PRIORITY_LABEL[p]}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </FormField>
      </div>
      <FormField id="mn-desc" label="Descrição" required error={errors.description}>
        <Textarea rows={4} maxLength={2000} value={description} onChange={(e) => setDescription(e.target.value)} {...fieldA11y('mn-desc', errors.description)} />
      </FormField>
    </FormDialog>
  )
}

export function MaintenanceStatusDialog({ maintenance, to, onClose }: { maintenance: MaintenanceDetail; to: MaintenanceStatus; onClose: () => void }) {
  const change = useChangeMaintenanceStatus(maintenance.id)
  const needsCost = maintenanceNeedsCost(to)
  const [cost, setCost] = useState(maintenance.costAmount !== null ? maintenance.costAmount.toLocaleString('pt-BR', { minimumFractionDigits: 2, useGrouping: false }) : '')
  const [chargeTo, setChargeTo] = useState<MaintenanceChargeTo | ''>(maintenance.chargeTo ?? '')
  const [comment, setComment] = useState('')
  const [errors, setErrors] = useState<Record<string, string>>({})
  const cancelling = to === 'Cancelada'

  return (
    <FormDialog
      title={`${MAINTENANCE_STATUS_LABEL[maintenance.status]} → ${MAINTENANCE_STATUS_LABEL[to]}`}
      description={needsCost ? 'Aprovação e conclusão exigem o custo e quem paga. Custo do proprietário pode ser deduzido do repasse.' : undefined}
      submitLabel={cancelling ? 'Cancelar manutenção' : 'Confirmar'}
      destructive={cancelling}
      onClose={onClose}
      onSubmit={async () => {
        const e: Record<string, string> = {}
        const value = readMoney(cost, { required: needsCost, allowZero: true })
        if (typeof value === 'string') e.cost = value
        if (needsCost && !chargeTo) e.chargeTo = 'Informe quem paga.'
        if (cancelling && !comment.trim()) e.comment = 'Informe o motivo do cancelamento.'
        setErrors(e)
        if (Object.keys(e).length) return false
        const parsedChargeTo = maintenanceChargeToSchema.safeParse(chargeTo)
        await change.mutateAsync({
          status: to,
          comment: comment.trim() || null,
          costAmount: typeof value === 'number' ? value : null,
          chargeTo: parsedChargeTo.success ? parsedChargeTo.data : null,
          version: maintenance.version,
        })
        toast.success(`Manutenção ${MAINTENANCE_STATUS_LABEL[to].toLowerCase()}.`)
      }}
    >
      {!cancelling && (
        <div className="grid gap-4 sm:grid-cols-2">
          <FormField id="ms-cost" label="Custo (R$)" required={needsCost} error={errors.cost} hint={maintenance.costAmount !== null ? `Atual ${formatCurrency(maintenance.costAmount)}` : undefined}>
            <Input inputMode="decimal" value={cost} onChange={(e) => setCost(e.target.value)} {...fieldA11y('ms-cost', errors.cost, maintenance.costAmount !== null)} />
          </FormField>
          <FormField id="ms-charge" label="Quem paga" required={needsCost} error={errors.chargeTo}>
            <Select value={chargeTo} onValueChange={(v) => setChargeTo(v as MaintenanceChargeTo)}>
              <SelectTrigger id="ms-charge" className="w-full" aria-invalid={errors.chargeTo ? true : undefined}>
                <SelectValue placeholder="Escolha" />
              </SelectTrigger>
              <SelectContent>
                {maintenanceChargeToSchema.options.map((c) => (
                  <SelectItem key={c} value={c}>
                    {MAINTENANCE_CHARGE_TO_LABEL[c]}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </FormField>
        </div>
      )}
      <FormField id="ms-comment" label={cancelling ? 'Motivo' : 'Comentário'} required={cancelling} error={errors.comment}>
        <Textarea rows={3} maxLength={500} value={comment} onChange={(e) => setComment(e.target.value)} {...fieldA11y('ms-comment', errors.comment)} />
      </FormField>
    </FormDialog>
  )
}
