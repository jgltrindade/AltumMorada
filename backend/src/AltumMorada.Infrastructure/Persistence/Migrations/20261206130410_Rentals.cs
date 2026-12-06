using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace AltumMorada.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Rentals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdjustmentIndexes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdjustmentIndexes", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalContracts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    PropertyId = table.Column<long>(type: "bigint", nullable: false),
                    OfferId = table.Column<long>(type: "bigint", nullable: true),
                    NegotiationId = table.Column<long>(type: "bigint", nullable: true),
                    BrokerId = table.Column<long>(type: "bigint", nullable: false),
                    StartDate = table.Column<DateTime>(type: "date", nullable: false),
                    EndDate = table.Column<DateTime>(type: "date", nullable: false),
                    InitialRent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrentRent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DueDay = table.Column<int>(type: "int", nullable: false),
                    AdjustmentIndexId = table.Column<long>(type: "bigint", nullable: false),
                    AdjustmentPeriodMonths = table.Column<int>(type: "int", nullable: false),
                    NextAdjustmentDate = table.Column<DateTime>(type: "date", nullable: false),
                    LateFeePercent = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    InterestPercentMonthly = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    AdminFeePercent = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    ProRata = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    TenantPaysCondo = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    TenantPaysIptu = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CondoAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    IptuMonthlyAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    SignedAt = table.Column<DateTime>(type: "date", nullable: true),
                    ActivatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    TerminatedAt = table.Column<DateTime>(type: "date", nullable: true),
                    TerminationReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalContracts", x => x.Id);
                    table.CheckConstraint("CK_RentalContracts_DueDay", "`DueDay` between 1 and 28");
                    table.CheckConstraint("CK_RentalContracts_Extras", "(`CondoAmount` is null or `CondoAmount` >= 0) and (`IptuMonthlyAmount` is null or `IptuMonthlyAmount` >= 0)");
                    table.CheckConstraint("CK_RentalContracts_Percents", "`LateFeePercent` between 0 and 100 and `InterestPercentMonthly` between 0 and 100 and `AdminFeePercent` between 0 and 100");
                    table.CheckConstraint("CK_RentalContracts_Period", "`EndDate` > `StartDate`");
                    table.CheckConstraint("CK_RentalContracts_Rent", "`InitialRent` > 0 and `CurrentRent` > 0");
                    table.ForeignKey(
                        name: "FK_RentalContracts_AdjustmentIndexes_AdjustmentIndexId",
                        column: x => x.AdjustmentIndexId,
                        principalTable: "AdjustmentIndexes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalContracts_Negotiations_NegotiationId",
                        column: x => x.NegotiationId,
                        principalTable: "Negotiations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalContracts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalContracts_PropertyOffers_OfferId",
                        column: x => x.OfferId,
                        principalTable: "PropertyOffers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalContracts_Users_BrokerId",
                        column: x => x.BrokerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "MaintenanceRequests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    ContractId = table.Column<long>(type: "bigint", nullable: true),
                    PropertyId = table.Column<long>(type: "bigint", nullable: false),
                    RequestedByType = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    RequesterName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    Title = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    Priority = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ResponsibleUserId = table.Column<long>(type: "bigint", nullable: true),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    CostAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ChargeTo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceRequests", x => x.Id);
                    table.CheckConstraint("CK_MaintenanceRequests_Cost", "`CostAmount` is null or `CostAmount` >= 0");
                    table.ForeignKey(
                        name: "FK_MaintenanceRequests_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRequests_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRequests_Users_ResponsibleUserId",
                        column: x => x.ResponsibleUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OwnerTransfers",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    ContractId = table.Column<long>(type: "bigint", nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "date", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "date", nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdminFeeAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DeductionsAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    BeneficiarySnapshot = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    ApprovedById = table.Column<long>(type: "bigint", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PaidAt = table.Column<DateTime>(type: "date", nullable: true),
                    PaymentReference = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CancelReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnerTransfers", x => x.Id);
                    table.CheckConstraint("CK_OwnerTransfers_Amounts", "`GrossAmount` >= 0 and `AdminFeeAmount` >= 0 and `DeductionsAmount` >= 0 and `NetAmount` >= 0 and `NetAmount` = `GrossAmount` - `AdminFeeAmount` - `DeductionsAmount`");
                    table.ForeignKey(
                        name: "FK_OwnerTransfers_Owners_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Owners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnerTransfers_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnerTransfers_Users_ApprovedById",
                        column: x => x.ApprovedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalAdjustments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ContractId = table.Column<long>(type: "bigint", nullable: false),
                    AdjustmentIndexId = table.Column<long>(type: "bigint", nullable: false),
                    BaseDate = table.Column<DateTime>(type: "date", nullable: false),
                    ReferencePeriod = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false),
                    Percent = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    Source = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    PreviousRent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewRent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveCompetence = table.Column<DateTime>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ProposedById = table.Column<long>(type: "bigint", nullable: false),
                    ProposedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ApprovedById = table.Column<long>(type: "bigint", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    AppliedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DecidedById = table.Column<long>(type: "bigint", nullable: true),
                    RejectionReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    PendingKey = table.Column<long>(type: "bigint", nullable: true, computedColumnSql: "(case when `Status` in ('Proposto', 'Aprovado') then `ContractId` end)", stored: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalAdjustments", x => x.Id);
                    table.CheckConstraint("CK_RentalAdjustments_Approver", "`ApprovedById` is null or `ApprovedById` <> `ProposedById`");
                    table.CheckConstraint("CK_RentalAdjustments_Rents", "`PreviousRent` > 0 and `NewRent` > 0");
                    table.ForeignKey(
                        name: "FK_RentalAdjustments_AdjustmentIndexes_AdjustmentIndexId",
                        column: x => x.AdjustmentIndexId,
                        principalTable: "AdjustmentIndexes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalAdjustments_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalAdjustments_Users_ApprovedById",
                        column: x => x.ApprovedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalAdjustments_Users_DecidedById",
                        column: x => x.DecidedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalAdjustments_Users_ProposedById",
                        column: x => x.ProposedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalCharges",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ContractId = table.Column<long>(type: "bigint", nullable: false),
                    Competence = table.Column<DateTime>(type: "date", nullable: false),
                    DueDate = table.Column<DateTime>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    GenerationBatchId = table.Column<string>(type: "varchar(36)", maxLength: 36, nullable: false),
                    InterestAccruedUntil = table.Column<DateTime>(type: "date", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CancelledById = table.Column<long>(type: "bigint", nullable: true),
                    CancelReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true),
                    ActiveKey = table.Column<DateTime>(type: "date", nullable: true, computedColumnSql: "(case when `Status` <> 'Cancelada' then `Competence` end)", stored: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalCharges", x => x.Id);
                    table.CheckConstraint("CK_RentalCharges_Amounts", "`TotalAmount` > 0 and `PaidAmount` >= 0 and `PaidAmount` <= `TotalAmount`");
                    table.CheckConstraint("CK_RentalCharges_Competence", "day(`Competence`) = 1");
                    table.ForeignKey(
                        name: "FK_RentalCharges_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalCharges_Users_CancelledById",
                        column: x => x.CancelledById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalContractParties",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ContractId = table.Column<long>(type: "bigint", nullable: false),
                    Role = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ClientId = table.Column<long>(type: "bigint", nullable: true),
                    OwnerId = table.Column<long>(type: "bigint", nullable: true),
                    SharePercent = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: true),
                    IsPrimary = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    StartDate = table.Column<DateTime>(type: "date", nullable: false),
                    EndDate = table.Column<DateTime>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalContractParties", x => x.Id);
                    table.CheckConstraint("CK_RentalContractParties_Period", "`EndDate` is null or `EndDate` >= `StartDate`");
                    table.CheckConstraint("CK_RentalContractParties_Subject", "(`Role` = 'Locador' and `OwnerId` is not null and `ClientId` is null and `SharePercent` > 0 and `SharePercent` <= 100) or (`Role` <> 'Locador' and `ClientId` is not null and `OwnerId` is null and `SharePercent` is null)");
                    table.ForeignKey(
                        name: "FK_RentalContractParties_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalContractParties_Owners_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Owners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalContractParties_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalGuarantees",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ContractId = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    GuarantorClientId = table.Column<long>(type: "bigint", nullable: true),
                    Insurer = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true),
                    PolicyNumber = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true),
                    ValidFrom = table.Column<DateTime>(type: "date", nullable: false),
                    ValidTo = table.Column<DateTime>(type: "date", nullable: true),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Notes = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalGuarantees", x => x.Id);
                    table.CheckConstraint("CK_RentalGuarantees_Amount", "`Amount` is null or `Amount` > 0");
                    table.CheckConstraint("CK_RentalGuarantees_Period", "`ValidTo` is null or `ValidTo` >= `ValidFrom`");
                    table.ForeignKey(
                        name: "FK_RentalGuarantees_Clients_GuarantorClientId",
                        column: x => x.GuarantorClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalGuarantees_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalOccurrences",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ContractId = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    OccurredOn = table.Column<DateTime>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    ResponsibleUserId = table.Column<long>(type: "bigint", nullable: true),
                    Resolution = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalOccurrences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RentalOccurrences_RentalContracts_ContractId",
                        column: x => x.ContractId,
                        principalTable: "RentalContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalOccurrences_Users_ResponsibleUserId",
                        column: x => x.ResponsibleUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "MaintenanceRequestEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    RequestId = table.Column<long>(type: "bigint", nullable: false),
                    FromStatus = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true),
                    ToStatus = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Comment = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceRequestEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceRequestEvents_MaintenanceRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "MaintenanceRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MaintenanceRequestEvents_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OwnerTransferDeductions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TransferId = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MaintenanceRequestId = table.Column<long>(type: "bigint", nullable: true),
                    AuthorizedById = table.Column<long>(type: "bigint", nullable: false),
                    AuthorizedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnerTransferDeductions", x => x.Id);
                    table.CheckConstraint("CK_OwnerTransferDeductions_Amount", "`Amount` > 0");
                    table.ForeignKey(
                        name: "FK_OwnerTransferDeductions_MaintenanceRequests_MaintenanceReque~",
                        column: x => x.MaintenanceRequestId,
                        principalTable: "MaintenanceRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnerTransferDeductions_OwnerTransfers_TransferId",
                        column: x => x.TransferId,
                        principalTable: "OwnerTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnerTransferDeductions_Users_AuthorizedById",
                        column: x => x.AuthorizedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalChargeItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ChargeId = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Beneficiary = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    AdminFeeApplies = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalChargeItems", x => x.Id);
                    table.CheckConstraint("CK_RentalChargeItems_Amount", "`Amount` <> 0");
                    table.ForeignKey(
                        name: "FK_RentalChargeItems_RentalCharges_ChargeId",
                        column: x => x.ChargeId,
                        principalTable: "RentalCharges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalChargeItems_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalPayments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    ChargeId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    PaymentDate = table.Column<DateTime>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Method = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    Reference = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    ReversesPaymentId = table.Column<long>(type: "bigint", nullable: true),
                    ReversalReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true),
                    LateChargesWaived = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    WaiverReason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedById = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalPayments", x => x.Id);
                    table.CheckConstraint("CK_RentalPayments_Amount", "`Amount` > 0");
                    table.CheckConstraint("CK_RentalPayments_Kind", "(`Kind` = 'Pagamento' and `ReversesPaymentId` is null) or (`Kind` = 'Estorno' and `ReversesPaymentId` is not null)");
                    table.ForeignKey(
                        name: "FK_RentalPayments_RentalCharges_ChargeId",
                        column: x => x.ChargeId,
                        principalTable: "RentalCharges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalPayments_RentalPayments_ReversesPaymentId",
                        column: x => x.ReversesPaymentId,
                        principalTable: "RentalPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalPayments_Users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "RentalPaymentAllocations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    PaymentId = table.Column<long>(type: "bigint", nullable: false),
                    ChargeItemId = table.Column<long>(type: "bigint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalPaymentAllocations", x => x.Id);
                    table.CheckConstraint("CK_RentalPaymentAllocations_Amount", "`Amount` <> 0");
                    table.ForeignKey(
                        name: "FK_RentalPaymentAllocations_RentalChargeItems_ChargeItemId",
                        column: x => x.ChargeItemId,
                        principalTable: "RentalChargeItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RentalPaymentAllocations_RentalPayments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "RentalPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OwnerTransferItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TransferId = table.Column<long>(type: "bigint", nullable: false),
                    AllocationId = table.Column<long>(type: "bigint", nullable: false),
                    OwnerId = table.Column<long>(type: "bigint", nullable: false),
                    SharePercent = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdminFeeAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Released = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ActiveKey = table.Column<long>(type: "bigint", nullable: true, computedColumnSql: "(case when `Released` = 0 then `AllocationId` end)", stored: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnerTransferItems", x => x.Id);
                    table.CheckConstraint("CK_OwnerTransferItems_Amounts", "`GrossAmount` >= 0 and `AdminFeeAmount` >= 0");
                    table.ForeignKey(
                        name: "FK_OwnerTransferItems_OwnerTransfers_TransferId",
                        column: x => x.TransferId,
                        principalTable: "OwnerTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnerTransferItems_Owners_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "Owners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OwnerTransferItems_RentalPaymentAllocations_AllocationId",
                        column: x => x.AllocationId,
                        principalTable: "RentalPaymentAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "UX_AdjustmentIndexes_Code",
                table: "AdjustmentIndexes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRequestEvents_CreatedById",
                table: "MaintenanceRequestEvents",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRequestEvents_RequestId_CreatedAt",
                table: "MaintenanceRequestEvents",
                columns: new[] { "RequestId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRequests_ContractId",
                table: "MaintenanceRequests",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRequests_PropertyId_Status",
                table: "MaintenanceRequests",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRequests_ResponsibleUserId",
                table: "MaintenanceRequests",
                column: "ResponsibleUserId");

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceRequests_Status_Priority",
                table: "MaintenanceRequests",
                columns: new[] { "Status", "Priority" });

            migrationBuilder.CreateIndex(
                name: "UX_MaintenanceRequests_Code",
                table: "MaintenanceRequests",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransferDeductions_AuthorizedById",
                table: "OwnerTransferDeductions",
                column: "AuthorizedById");

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransferDeductions_MaintenanceRequestId",
                table: "OwnerTransferDeductions",
                column: "MaintenanceRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransferDeductions_TransferId",
                table: "OwnerTransferDeductions",
                column: "TransferId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransferItems_AllocationId",
                table: "OwnerTransferItems",
                column: "AllocationId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransferItems_OwnerId",
                table: "OwnerTransferItems",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransferItems_TransferId",
                table: "OwnerTransferItems",
                column: "TransferId");

            migrationBuilder.CreateIndex(
                name: "UX_OwnerTransferItems_ActiveKey_OwnerId",
                table: "OwnerTransferItems",
                columns: new[] { "ActiveKey", "OwnerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransfers_ApprovedById",
                table: "OwnerTransfers",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransfers_ContractId_Status",
                table: "OwnerTransfers",
                columns: new[] { "ContractId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OwnerTransfers_OwnerId_Status",
                table: "OwnerTransfers",
                columns: new[] { "OwnerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_OwnerTransfers_Code",
                table: "OwnerTransfers",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalAdjustments_AdjustmentIndexId",
                table: "RentalAdjustments",
                column: "AdjustmentIndexId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalAdjustments_ApprovedById",
                table: "RentalAdjustments",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_RentalAdjustments_ContractId_ProposedAt",
                table: "RentalAdjustments",
                columns: new[] { "ContractId", "ProposedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalAdjustments_DecidedById",
                table: "RentalAdjustments",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_RentalAdjustments_ProposedById",
                table: "RentalAdjustments",
                column: "ProposedById");

            migrationBuilder.CreateIndex(
                name: "UX_RentalAdjustments_PendingKey",
                table: "RentalAdjustments",
                column: "PendingKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalChargeItems_CreatedById",
                table: "RentalChargeItems",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "UX_RentalChargeItems_ChargeId_SortOrder",
                table: "RentalChargeItems",
                columns: new[] { "ChargeId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalCharges_CancelledById",
                table: "RentalCharges",
                column: "CancelledById");

            migrationBuilder.CreateIndex(
                name: "IX_RentalCharges_Competence_Status",
                table: "RentalCharges",
                columns: new[] { "Competence", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalCharges_Status_DueDate",
                table: "RentalCharges",
                columns: new[] { "Status", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "UX_RentalCharges_ContractId_ActiveKey",
                table: "RentalCharges",
                columns: new[] { "ContractId", "ActiveKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalContractParties_ClientId",
                table: "RentalContractParties",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalContractParties_ContractId_EndDate",
                table: "RentalContractParties",
                columns: new[] { "ContractId", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalContractParties_OwnerId",
                table: "RentalContractParties",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalContracts_AdjustmentIndexId",
                table: "RentalContracts",
                column: "AdjustmentIndexId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalContracts_BrokerId_Status",
                table: "RentalContracts",
                columns: new[] { "BrokerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalContracts_NegotiationId",
                table: "RentalContracts",
                column: "NegotiationId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalContracts_OfferId",
                table: "RentalContracts",
                column: "OfferId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalContracts_PropertyId_Status",
                table: "RentalContracts",
                columns: new[] { "PropertyId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalContracts_Status_NextAdjustmentDate",
                table: "RentalContracts",
                columns: new[] { "Status", "NextAdjustmentDate" });

            migrationBuilder.CreateIndex(
                name: "UX_RentalContracts_Code",
                table: "RentalContracts",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalGuarantees_ContractId",
                table: "RentalGuarantees",
                column: "ContractId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalGuarantees_GuarantorClientId",
                table: "RentalGuarantees",
                column: "GuarantorClientId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalGuarantees_Status_ValidTo",
                table: "RentalGuarantees",
                columns: new[] { "Status", "ValidTo" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalOccurrences_ContractId_OccurredOn",
                table: "RentalOccurrences",
                columns: new[] { "ContractId", "OccurredOn" });

            migrationBuilder.CreateIndex(
                name: "IX_RentalOccurrences_ResponsibleUserId",
                table: "RentalOccurrences",
                column: "ResponsibleUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalPaymentAllocations_ChargeItemId",
                table: "RentalPaymentAllocations",
                column: "ChargeItemId");

            migrationBuilder.CreateIndex(
                name: "UX_RentalPaymentAllocations_PaymentId_ChargeItemId",
                table: "RentalPaymentAllocations",
                columns: new[] { "PaymentId", "ChargeItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalPayments_ChargeId",
                table: "RentalPayments",
                column: "ChargeId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalPayments_CreatedById",
                table: "RentalPayments",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_RentalPayments_PaymentDate",
                table: "RentalPayments",
                column: "PaymentDate");

            migrationBuilder.CreateIndex(
                name: "UX_RentalPayments_IdempotencyKey",
                table: "RentalPayments",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_RentalPayments_ReversesPaymentId",
                table: "RentalPayments",
                column: "ReversesPaymentId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaintenanceRequestEvents");

            migrationBuilder.DropTable(
                name: "OwnerTransferDeductions");

            migrationBuilder.DropTable(
                name: "OwnerTransferItems");

            migrationBuilder.DropTable(
                name: "RentalAdjustments");

            migrationBuilder.DropTable(
                name: "RentalContractParties");

            migrationBuilder.DropTable(
                name: "RentalGuarantees");

            migrationBuilder.DropTable(
                name: "RentalOccurrences");

            migrationBuilder.DropTable(
                name: "MaintenanceRequests");

            migrationBuilder.DropTable(
                name: "OwnerTransfers");

            migrationBuilder.DropTable(
                name: "RentalPaymentAllocations");

            migrationBuilder.DropTable(
                name: "RentalChargeItems");

            migrationBuilder.DropTable(
                name: "RentalPayments");

            migrationBuilder.DropTable(
                name: "RentalCharges");

            migrationBuilder.DropTable(
                name: "RentalContracts");

            migrationBuilder.DropTable(
                name: "AdjustmentIndexes");
        }
    }
}
