using AltumMorada.Domain.Commercial;
using AltumMorada.Domain.Common;
using AltumMorada.Domain.Properties;

namespace AltumMorada.UnitTests.Commercial;

public class RoundRobinTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void PickNext_takes_first_after_cursor_and_wraps_to_start()
    {
        QueueEntry[] queue = [new(10, 3), new(20, 5), new(30, 9)];
        Assert.Equal(10, RoundRobin.PickNext(queue, 0)!.BrokerId);
        Assert.Equal(20, RoundRobin.PickNext(queue, 3)!.BrokerId);
        Assert.Equal(30, RoundRobin.PickNext(queue, 5)!.BrokerId);
        Assert.Equal(10, RoundRobin.PickNext(queue, 9)!.BrokerId); // volta ao início
        Assert.Equal(30, RoundRobin.PickNext(queue, 7)!.BrokerId); // cursor de corretor que saiu da fila
        Assert.Null(RoundRobin.PickNext([], 0));
    }

    [Fact]
    public void Upcoming_order_starts_after_cursor()
    {
        QueueEntry[] queue = [new(30, 9), new(10, 3), new(20, 5)];
        Assert.Equal([20L, 30L, 10L], RoundRobin.UpcomingOrder(queue, 3).Select(e => e.BrokerId));
    }

    [Fact]
    public void Valid_presence_renewal_keeps_position_and_expired_goes_to_end()
    {
        var state = LeadDistributionState.Initial(Now);
        var validity = TimeSpan.FromHours(5);
        var presence = BrokerPresence.Start(1, state.TakeQueuePosition(Now), Now, validity);
        Assert.Equal(1, presence.QueuePosition);
        state.TakeQueuePosition(Now); // outro corretor entrou (posição 2)

        var renewed = presence.Confirm(Now.AddHours(4), validity, () => state.TakeQueuePosition(Now));
        Assert.False(renewed);
        Assert.Equal(1, presence.QueuePosition);
        Assert.Equal(Now.AddHours(9), presence.ExpiresAt);

        var rejoined = presence.Confirm(Now.AddHours(10), validity, () => state.TakeQueuePosition(Now));
        Assert.True(rejoined);
        Assert.Equal(3, presence.QueuePosition);
        Assert.Equal(4, state.NextQueuePosition);
    }

    [Fact]
    public void Qr_token_is_valid_only_before_expiry()
    {
        var token = new QrToken(new string('a', 64), Now, TimeSpan.FromMinutes(5), null);
        Assert.True(token.IsValid(Now.AddMinutes(4)));
        Assert.False(token.IsValid(Now.AddMinutes(5)));
    }
}

public class LeadTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc);

    private static Lead NewLead(string? phone = "(41) 99999-0000", string? email = null) =>
        new(new LeadDetails("Maria", phone, email, LeadSource.Site, LeadInterest.Compra, null, null, null, null), Now);

    [Fact]
    public void Contact_is_required_and_phone_is_normalized()
    {
        Assert.Equal("leads.contact_required", Assert.Throws<BusinessRuleException>(() => NewLead(null, " ")).Code);
        Assert.Equal("leads.invalid_phone", Assert.Throws<BusinessRuleException>(() => NewLead("1234")).Code);
        var lead = NewLead(email: "MARIA@Example.com");
        Assert.Equal("41999990000", lead.NormalizedPhone);
        Assert.Equal("maria@example.com", lead.Email);
        Assert.Equal(LeadStage.Novo, lead.Stage);
    }

    [Fact]
    public void Lost_requires_reason_and_reopening_requires_permission()
    {
        var lead = NewLead();
        Assert.Equal("leads.lost_reason_required", Assert.Throws<BusinessRuleException>(() => lead.ChangeStage(LeadStage.Perdido, " ", false, Now)).Code);
        Assert.Equal(LeadStage.Novo, lead.ChangeStage(LeadStage.Perdido, "Sem orçamento", false, Now));
        Assert.Equal("Sem orçamento", lead.LostReason);
        Assert.Equal("leads.reopen_forbidden", Assert.Throws<BusinessRuleException>(() => lead.ChangeStage(LeadStage.EmContato, null, false, Now)).Code);
        lead.ChangeStage(LeadStage.EmContato, null, true, Now);
        Assert.Null(lead.LostReason);
    }

    [Fact]
    public void Automatic_advance_only_moves_forward()
    {
        var lead = NewLead();
        Assert.True(lead.AdvanceTo(LeadStage.Proposta, Now));
        Assert.False(lead.AdvanceTo(LeadStage.VisitaAgendada, Now));
        Assert.Equal(LeadStage.Proposta, lead.Stage);
        lead.ChangeStage(LeadStage.Perdido, "Desistiu", false, Now);
        Assert.False(lead.AdvanceTo(LeadStage.Ganho, Now)); // perdido não é reaberto automaticamente
    }

    [Fact]
    public void Round_robin_never_reassigns_but_manual_can()
    {
        var lead = NewLead();
        Assert.Null(lead.AssignTo(7, AssignmentMode.RoundRobin, Now));
        Assert.Equal("leads.already_assigned", Assert.Throws<BusinessRuleException>(() => lead.AssignTo(8, AssignmentMode.RoundRobin, Now)).Code);
        Assert.Equal("leads.same_broker", Assert.Throws<BusinessRuleException>(() => lead.AssignTo(7, AssignmentMode.Manual, Now)).Code);
        Assert.Equal(7, lead.AssignTo(8, AssignmentMode.Manual, Now));
        Assert.Equal(AssignmentMode.Manual, lead.AssignmentMode);
    }
}

public class NegotiationTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 5);

    private static void SetId(Entity e, long id) => typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(e, id);

    private static Negotiation NewNegotiation() => new("NG-000001", 1, 2, 3, 4, null, NegotiationType.Compra, 500_000m, null, Now);

    private static Proposal Propose(Negotiation n, long id, decimal amount, bool send = true, DateOnly? validUntil = null)
    {
        var p = n.AddProposal(amount, null, PaymentMethod.Financiamento, validUntil ?? Today.AddDays(10), send, Today, Now, 1);
        SetId(p, id);
        return p;
    }

    [Fact]
    public void Type_must_match_offer_purpose()
    {
        Assert.True(Negotiation.TypeMatchesOffer(NegotiationType.Compra, OfferPurpose.Venda));
        Assert.True(Negotiation.TypeMatchesOffer(NegotiationType.Venda, OfferPurpose.Venda));
        Assert.True(Negotiation.TypeMatchesOffer(NegotiationType.Locacao, OfferPurpose.Locacao));
        Assert.False(Negotiation.TypeMatchesOffer(NegotiationType.Compra, OfferPurpose.Locacao));
    }

    [Fact]
    public void Accepting_rejects_other_open_proposals_and_allows_win()
    {
        var n = NewNegotiation();
        var a = Propose(n, 1, 450_000m);
        var b = Propose(n, 2, 470_000m);
        Assert.Equal(NegotiationStatus.Proposta, n.Status);

        n.ChangeProposalStatus(2, ProposalStatus.ContraProposta, 480_000m, "Proprietário pede mais", Today, Now, 1);
        Assert.Equal(480_000m, b.Amount);
        var affected = n.ChangeProposalStatus(2, ProposalStatus.Aceita, null, null, Today, Now, 1);
        Assert.Equal([a], affected);
        Assert.Equal(ProposalStatus.Recusada, a.Status);

        var won = n.Win(Now);
        Assert.Same(b, won);
        Assert.Equal(NegotiationStatus.Ganha, n.Status);
        Assert.Equal(480_000m, n.ClosedAmount);
        Assert.Equal("negotiations.closed", Assert.Throws<BusinessRuleException>(() => Propose(n, 3, 1m)).Code);
    }

    [Fact]
    public void Win_requires_accepted_proposal_and_status_change_cannot_win()
    {
        var n = NewNegotiation();
        Propose(n, 1, 450_000m);
        Assert.Equal("negotiations.no_accepted_proposal", Assert.Throws<BusinessRuleException>(() => n.Win(Now)).Code);
        Assert.Equal("negotiations.win_requires_conversion",
            Assert.Throws<BusinessRuleException>(() => n.ChangeStatus(NegotiationStatus.Ganha, null, Now, 1)).Code);
    }

    [Fact]
    public void Expired_proposal_is_consolidated_and_cannot_be_accepted()
    {
        var n = NewNegotiation();
        var p = Propose(n, 1, 450_000m, validUntil: Today);
        Assert.Equal(ProposalStatus.Enviada, p.EffectiveStatus(Today));
        Assert.Equal(ProposalStatus.Expirada, p.EffectiveStatus(Today.AddDays(1)));
        var ex = Assert.Throws<BusinessRuleException>(() =>
            n.ChangeProposalStatus(1, ProposalStatus.Aceita, null, null, Today.AddDays(1), Now, 1));
        Assert.Equal("proposals.expired", ex.Code);
        Assert.Equal(ProposalStatus.Expirada, p.Status);
        Assert.Equal(NegotiationStatus.EmAndamento, n.Status); // sem proposta em aberto, volta para andamento
    }

    [Fact]
    public void Losing_requires_reason_and_cancels_open_proposals()
    {
        var n = NewNegotiation();
        var p = Propose(n, 1, 450_000m);
        Assert.Equal("negotiations.lost_reason_required",
            Assert.Throws<BusinessRuleException>(() => n.ChangeStatus(NegotiationStatus.Perdida, "", Now, 1)).Code);
        n.ChangeStatus(NegotiationStatus.Perdida, "Comprou outro imóvel", Now, 1);
        Assert.Equal(ProposalStatus.Cancelada, p.Status);
        Assert.Equal(Now, n.ClosedAt);
    }

    [Fact]
    public void Draft_can_be_edited_only_while_draft()
    {
        var n = NewNegotiation();
        var draft = Propose(n, 1, 450_000m, send: false);
        n.UpdateProposal(1, 455_000m, "Entrada de 20%", PaymentMethod.AVista, Today.AddDays(5), Today);
        Assert.Equal(455_000m, draft.Amount);
        n.ChangeProposalStatus(1, ProposalStatus.Enviada, null, null, Today, Now, 1);
        Assert.Equal("proposals.not_draft", Assert.Throws<BusinessRuleException>(() =>
            n.UpdateProposal(1, 1m, null, PaymentMethod.AVista, Today, Today)).Code);
        Assert.Equal(2, draft.Events.Count); // criação (rascunho) e envio; edição de rascunho não gera evento
    }
}

public class VisitTests
{
    private static readonly DateTime Now = new(2026, 12, 5, 15, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Period_rules_and_status_transitions()
    {
        Assert.Equal("visits.invalid_period", Assert.Throws<BusinessRuleException>(() =>
            new PropertyVisit(1, 2, 3, null, null, Now.AddHours(2), Now.AddHours(1), null, Now)).Code);
        Assert.Equal("visits.too_long", Assert.Throws<BusinessRuleException>(() =>
            new PropertyVisit(1, 2, 3, null, null, Now.AddHours(1), Now.AddHours(10), null, Now)).Code);
        Assert.Equal("visits.in_past", Assert.Throws<BusinessRuleException>(() =>
            new PropertyVisit(1, 2, 3, null, null, Now.AddHours(-1), Now, null, Now)).Code);

        var visit = new PropertyVisit(1, 2, 3, null, null, Now.AddHours(1), Now.AddHours(2), null, Now);
        Assert.Equal("visits.not_started", Assert.Throws<BusinessRuleException>(() =>
            visit.ChangeStatus(VisitStatus.Realizada, null, null, Now)).Code);
        visit.ChangeStatus(VisitStatus.Confirmada, null, null, Now);
        visit.ChangeStatus(VisitStatus.Realizada, "Gostou", "Achou a cozinha pequena", Now.AddHours(2));
        Assert.Equal(VisitStatus.Realizada, visit.Status);
        Assert.Equal("visits.closed", Assert.Throws<BusinessRuleException>(() =>
            visit.Reschedule(3, Now.AddHours(5), Now.AddHours(6), null, Now)).Code);
    }

    [Fact]
    public void Overlap_detection_is_half_open()
    {
        Assert.True(PropertyVisit.Overlaps(Now, Now.AddHours(1), Now.AddMinutes(30), Now.AddHours(2)));
        Assert.False(PropertyVisit.Overlaps(Now, Now.AddHours(1), Now.AddHours(1), Now.AddHours(2)));
    }
}
