namespace AltumMorada.Domain.Commercial;

public enum LeadSource { Site, Portal, Indicacao, Telefone, WhatsApp, Placa, Redes, Presencial, Outro }

public enum LeadInterest { Compra, Locacao }

/// <summary>Etapas do funil (ordem relevante para avanço automático).</summary>
public enum LeadStage { Novo, EmContato, VisitaAgendada, Proposta, Ganho, Perdido }

public enum AssignmentMode { RoundRobin, Manual }

public enum LeadNoteKind { Nota, Ligacao, Mensagem, MudancaEtapa, Atribuicao }

public enum DistributionTrigger { LeadCriado, PresencaConfirmada, Manual }

public enum NegotiationType { Compra, Venda, Locacao }

public enum NegotiationStatus { Aberta, EmAndamento, Proposta, Ganha, Perdida, Cancelada }

public enum VisitStatus { Agendada, Confirmada, Realizada, Cancelada, NaoCompareceu }

public enum ProposalStatus { Rascunho, Enviada, ContraProposta, Aceita, Recusada, Expirada, Cancelada }

public enum PaymentMethod { AVista, Financiamento, FGTS, Permuta, Parcelado, Outro }

public static class LeadStages
{
    public static bool IsClosed(LeadStage s) => s is LeadStage.Ganho or LeadStage.Perdido;
}

public static class NegotiationStatuses
{
    public static bool IsOpen(NegotiationStatus s) => s is NegotiationStatus.Aberta or NegotiationStatus.EmAndamento or NegotiationStatus.Proposta;
}

public static class ProposalStatuses
{
    public static bool IsOpen(ProposalStatus s) => s is ProposalStatus.Rascunho or ProposalStatus.Enviada or ProposalStatus.ContraProposta;
}
