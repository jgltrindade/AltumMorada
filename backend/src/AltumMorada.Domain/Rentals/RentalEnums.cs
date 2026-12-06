namespace AltumMorada.Domain.Rentals;

/// <summary>EmElaboracao → AguardandoAssinatura → Ativo ↔ Suspenso → Encerrado | Rescindido.</summary>
public enum ContractStatus { EmElaboracao, AguardandoAssinatura, Ativo, Suspenso, Encerrado, Rescindido }

public enum ContractPartyRole { Locador, Locatario, Fiador, Procurador }

public enum GuaranteeType { Caucao, Fiador, SeguroFianca, TituloCapitalizacao, SemGarantia }

public enum GuaranteeStatus { Vigente, Vencida, Devolvida, Executada, Cancelada }

public enum ChargeStatus { Pendente, ParcialmentePaga, Paga, Cancelada }

public enum ChargeItemType { Aluguel, AluguelProRata, Condominio, Iptu, TaxaExtra, Desconto, Multa, Juros, Ajuste }

public enum ChargeBeneficiary { Proprietario, Imobiliaria, Terceiro }

public enum PaymentKind { Pagamento, Estorno }

public enum PaymentMethod { Pix, Boleto, Transferencia, Dinheiro, Cheque, Cartao, Outro }

public enum AdjustmentStatus { Proposto, Aprovado, Aplicado, Rejeitado, Cancelado }

public enum TransferStatus { Calculado, Aprovado, Pago, Cancelado }

public enum DeductionType { Manutencao, Iptu, Condominio, Outro }

public enum OccurrenceType { Notificacao, Reclamacao, Vistoria, Acordo, Outro }

public enum OccurrenceStatus { Aberta, Resolvida, Cancelada }

public enum MaintenanceRequester { Locatario, Proprietario, Imobiliaria }

public enum MaintenancePriority { Baixa, Media, Alta, Urgente }

/// <summary>Aberta → EmAnalise → Aprovada → EmExecucao → Concluida; qualquer etapa em aberto → Cancelada.</summary>
public enum MaintenanceStatus { Aberta, EmAnalise, Aprovada, EmExecucao, Concluida, Cancelada }

public enum MaintenanceChargeTo { Proprietario, Locatario, Imobiliaria }

public static class ContractStatuses
{
    /// <summary>Situações que ocupam o imóvel no período (sobreposição proibida).</summary>
    public static readonly IReadOnlySet<ContractStatus> Occupying = new HashSet<ContractStatus>
    {
        ContractStatus.AguardandoAssinatura, ContractStatus.Ativo, ContractStatus.Suspenso,
    };

    public static bool IsTerminated(ContractStatus s) => s is ContractStatus.Encerrado or ContractStatus.Rescindido;
}
