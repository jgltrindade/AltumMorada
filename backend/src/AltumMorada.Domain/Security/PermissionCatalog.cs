namespace AltumMorada.Domain.Security;

/// <summary>Definição de uma permissão do catálogo.</summary>
public sealed record PermissionDefinition(string Code, string Module, string Description);

/// <summary>
/// Catálogo de permissões e perfis padrão (seed). Fonte: docs/business-rules.md §1.
/// O seed é idempotente: cria o que falta, não remove permissões atribuídas manualmente.
/// </summary>
public static class Permissions
{
    // Administração
    public const string UsersManage = "users.manage";
    public const string UsersRead = "users.read";
    public const string RolesManage = "roles.manage";
    public const string SettingsManage = "settings.manage";
    public const string BrokersManage = "brokers.manage";
    public const string AuditRead = "audit.read";
    /// <summary>Sem esta permissão, o usuário só vê os registros atribuídos a ele (escopo do corretor).</summary>
    public const string RecordsAll = "records.all";

    // Imóveis
    public const string PropertiesRead = "properties.read";
    public const string PropertiesWrite = "properties.write";
    public const string OffersWrite = "offers.write";
    public const string PropertyImagesWrite = "properties.images.write";

    // Proprietários e clientes
    public const string OwnersRead = "owners.read";
    public const string OwnersWrite = "owners.write";
    public const string OwnersBankRead = "owners.bank.read";
    public const string ClientsRead = "clients.read";
    public const string ClientsWrite = "clients.write";

    // Comercial
    public const string LeadsRead = "leads.read";
    public const string LeadsWrite = "leads.write";
    public const string LeadsAssign = "leads.assign";
    public const string PresenceQrDisplay = "presence.qr.display";
    public const string PresenceConfirm = "presence.confirm";
    public const string NegotiationsRead = "negotiations.read";
    public const string NegotiationsWrite = "negotiations.write";
    public const string VisitsRead = "visits.read";
    public const string VisitsWrite = "visits.write";
    public const string ProposalsRead = "proposals.read";
    public const string ProposalsWrite = "proposals.write";

    // Locações
    public const string ContractsRead = "rentals.contracts.read";
    public const string ContractsWrite = "rentals.contracts.write";
    public const string ContractsActivate = "rentals.contracts.activate";
    public const string ContractsTerminate = "rentals.contracts.terminate";
    public const string ChargesGenerate = "rentals.charges.generate";
    public const string ChargesCancel = "rentals.charges.cancel";
    public const string PaymentsRegister = "rentals.payments.register";
    public const string PaymentsReverse = "rentals.payments.reverse";
    public const string AdjustmentsPropose = "rentals.adjustments.propose";
    public const string AdjustmentsApprove = "rentals.adjustments.approve";
    public const string TransfersCalculate = "transfers.calculate";
    public const string TransfersApprove = "transfers.approve";
    public const string TransfersMarkPaid = "transfers.markPaid";
    public const string MaintenanceRead = "maintenance.read";
    public const string MaintenanceWrite = "maintenance.write";
    public const string OccurrencesRead = "occurrences.read";
    public const string OccurrencesWrite = "occurrences.write";

    // Documentos e relatórios
    public const string DocumentsRead = "documents.read";
    public const string DocumentsWrite = "documents.write";
    public const string ReportsFinancial = "reports.financial";
    public const string ReportsCommercial = "reports.commercial";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(UsersManage, "Administração", "Gerenciar usuários, perfis de acesso e senhas"),
        new(UsersRead, "Administração", "Consultar usuários, corretores e funcionários"),
        new(RolesManage, "Administração", "Alterar permissões dos perfis"),
        new(SettingsManage, "Administração", "Alterar configurações do sistema"),
        new(BrokersManage, "Administração", "Cadastrar e ativar/desativar corretores"),
        new(AuditRead, "Administração", "Consultar trilha de auditoria"),
        new(RecordsAll, "Administração", "Acessar todos os registros (sem esta permissão, apenas os atribuídos ao usuário)"),

        new(PropertiesRead, "Imóveis", "Consultar imóveis"),
        new(PropertiesWrite, "Imóveis", "Cadastrar e alterar imóveis"),
        new(OffersWrite, "Imóveis", "Cadastrar e alterar ofertas de venda/locação"),
        new(PropertyImagesWrite, "Imóveis", "Gerenciar imagens de imóveis"),

        new(OwnersRead, "Proprietários", "Consultar proprietários"),
        new(OwnersWrite, "Proprietários", "Cadastrar e alterar proprietários"),
        new(OwnersBankRead, "Proprietários", "Ver dados bancários de proprietários"),
        new(ClientsRead, "Clientes", "Consultar clientes"),
        new(ClientsWrite, "Clientes", "Cadastrar e alterar clientes"),

        new(LeadsRead, "Comercial", "Consultar leads"),
        new(LeadsWrite, "Comercial", "Cadastrar e alterar leads"),
        new(LeadsAssign, "Comercial", "Atribuir leads manualmente e disparar a roleta"),
        new(PresenceQrDisplay, "Comercial", "Exibir o QR Code de presença"),
        new(PresenceConfirm, "Comercial", "Confirmar presença na roleta"),
        new(NegotiationsRead, "Comercial", "Consultar negociações"),
        new(NegotiationsWrite, "Comercial", "Cadastrar e alterar negociações"),
        new(VisitsRead, "Comercial", "Consultar visitas"),
        new(VisitsWrite, "Comercial", "Agendar e alterar visitas"),
        new(ProposalsRead, "Comercial", "Consultar propostas"),
        new(ProposalsWrite, "Comercial", "Cadastrar e alterar propostas"),

        new(ContractsRead, "Locações", "Consultar contratos de locação"),
        new(ContractsWrite, "Locações", "Cadastrar e alterar contratos em elaboração"),
        new(ContractsActivate, "Locações", "Ativar contratos"),
        new(ContractsTerminate, "Locações", "Encerrar e rescindir contratos"),
        new(ChargesGenerate, "Financeiro", "Gerar cobranças"),
        new(ChargesCancel, "Financeiro", "Cancelar cobranças"),
        new(PaymentsRegister, "Financeiro", "Registrar pagamentos"),
        new(PaymentsReverse, "Financeiro", "Estornar pagamentos e dispensar encargos"),
        new(AdjustmentsPropose, "Financeiro", "Propor reajustes"),
        new(AdjustmentsApprove, "Financeiro", "Aprovar reajustes"),
        new(TransfersCalculate, "Financeiro", "Calcular repasses"),
        new(TransfersApprove, "Financeiro", "Aprovar repasses"),
        new(TransfersMarkPaid, "Financeiro", "Registrar pagamento de repasses"),
        new(MaintenanceRead, "Locações", "Consultar manutenções"),
        new(MaintenanceWrite, "Locações", "Registrar e alterar manutenções"),
        new(OccurrencesRead, "Locações", "Consultar ocorrências"),
        new(OccurrencesWrite, "Locações", "Registrar ocorrências"),

        new(DocumentsRead, "Documentos", "Consultar e baixar documentos"),
        new(DocumentsWrite, "Documentos", "Enviar e remover documentos"),
        new(ReportsFinancial, "Relatórios", "Relatórios financeiros"),
        new(ReportsCommercial, "Relatórios", "Relatórios comerciais"),
    ];
}

/// <summary>Perfis padrão e suas permissões iniciais.</summary>
public static class SystemRoles
{
    public const string Administrator = "Administrador";
    public const string Manager = "Gerente";
    public const string Broker = "Corretor";
    public const string Assistant = "Assistente";

    public static IReadOnlyDictionary<string, string> Descriptions { get; } = new Dictionary<string, string>
    {
        [Administrator] = "Acesso completo, usuários, permissões e configurações",
        [Manager] = "Gestão operacional, comercial e financeira",
        [Broker] = "Leads, clientes, imóveis e negociações atribuídos",
        [Assistant] = "Cadastros e atividades administrativas autorizadas",
    };

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> DefaultPermissions { get; } = BuildDefaults();

    private static Dictionary<string, IReadOnlyList<string>> BuildDefaults()
    {
        var all = Permissions.All.Select(p => p.Code).ToList();

        string[] adminOnly = [Permissions.UsersManage, Permissions.RolesManage, Permissions.SettingsManage, Permissions.PresenceConfirm];
        var manager = all.Where(c => !adminOnly.Contains(c)).ToList();

        // Corretor: o escopo "somente atribuídos/próprios" é aplicado na camada Application.
        string[] broker =
        [
            Permissions.PropertiesRead, Permissions.PropertiesWrite, Permissions.OffersWrite, Permissions.PropertyImagesWrite,
            Permissions.OwnersRead, Permissions.ClientsRead, Permissions.ClientsWrite,
            Permissions.LeadsRead, Permissions.LeadsWrite, Permissions.PresenceConfirm,
            Permissions.NegotiationsRead, Permissions.NegotiationsWrite, Permissions.VisitsRead, Permissions.VisitsWrite,
            Permissions.ProposalsRead, Permissions.ProposalsWrite,
            Permissions.ContractsRead, Permissions.MaintenanceRead, Permissions.OccurrencesRead,
            Permissions.DocumentsRead, Permissions.DocumentsWrite, Permissions.ReportsCommercial,
        ];

        string[] assistant =
        [
            Permissions.UsersRead, Permissions.RecordsAll,
            Permissions.PropertiesRead, Permissions.PropertiesWrite, Permissions.OffersWrite, Permissions.PropertyImagesWrite,
            Permissions.OwnersRead, Permissions.OwnersWrite, Permissions.ClientsRead, Permissions.ClientsWrite,
            Permissions.LeadsRead, Permissions.LeadsWrite, Permissions.PresenceQrDisplay,
            Permissions.NegotiationsRead, Permissions.VisitsRead, Permissions.ProposalsRead,
            Permissions.ContractsRead, Permissions.ContractsWrite,
            Permissions.ChargesGenerate, Permissions.PaymentsRegister, Permissions.AdjustmentsPropose, Permissions.TransfersCalculate,
            Permissions.MaintenanceRead, Permissions.MaintenanceWrite, Permissions.OccurrencesRead, Permissions.OccurrencesWrite,
            Permissions.DocumentsRead, Permissions.DocumentsWrite,
        ];

        return new Dictionary<string, IReadOnlyList<string>>
        {
            [Administrator] = all.Where(c => c != Permissions.PresenceConfirm).ToList(),
            [Manager] = manager,
            [Broker] = broker,
            [Assistant] = assistant,
        };
    }
}
