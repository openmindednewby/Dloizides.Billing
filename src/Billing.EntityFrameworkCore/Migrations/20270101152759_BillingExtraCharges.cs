using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingExtraCharges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "billing",
                table: "InvoiceLines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "billing",
                table: "CreditNoteLines",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExtraCharges",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FirstMonth = table.Column<DateOnly>(type: "date", nullable: false),
                    LastMonth = table.Column<DateOnly>(type: "date", nullable: true),
                    AddedLastMonth = table.Column<DateOnly>(type: "date", nullable: true),
                    ReplacesId = table.Column<long>(type: "bigint", nullable: true),
                    RemovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AddedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AddedByTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    AddedByUserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExtraCharges", x => x.Id);
                    table.CheckConstraint("CK_ExtraCharges_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_ExtraCharges_Kind", "\"Kind\" = 'PerPeriod' OR (\"Kind\" = 'OneOff' AND \"LastMonth\" IS NULL)");
                    table.CheckConstraint("CK_ExtraCharges_Months", "\"LastMonth\" IS NULL OR \"LastMonth\" >= \"FirstMonth\"");
                    table.ForeignKey(
                        name: "FK_ExtraCharges_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExtraCharges_ExtraCharges_ReplacesId",
                        column: x => x.ReplacesId,
                        principalSchema: "billing",
                        principalTable: "ExtraCharges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExtraCharges_AccountId_OperationId",
                schema: "billing",
                table: "ExtraCharges",
                columns: new[] { "AccountId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExtraCharges_ReplacesId",
                schema: "billing",
                table: "ExtraCharges",
                column: "ReplacesId");

            migrationBuilder.Sql("""
                CREATE TRIGGER "ExtraCharges_reject_mutation" BEFORE DELETE OR UPDATE OF "Id", "OperationId", "AccountId", "Name", "Amount", "Kind", "FirstMonth", "AddedLastMonth", "ReplacesId", "AddedByUserId", "AddedByTenantId", "AddedAtUtc" ON billing."ExtraCharges"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "ExtraCharges_reject_truncate" BEFORE TRUNCATE ON billing."ExtraCharges"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExtraCharges",
                schema: "billing");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "billing",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "billing",
                table: "CreditNoteLines");
        }
    }
}
