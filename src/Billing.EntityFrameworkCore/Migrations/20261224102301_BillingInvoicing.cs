using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingInvoicing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Mode",
                schema: "billing",
                table: "Accounts",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "FullMonth");

            migrationBuilder.AddColumn<string>(
                name: "Vat",
                schema: "billing",
                table: "Accounts",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DocumentSeries",
                schema: "billing",
                columns: table => new
                {
                    Series = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    Next = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentSeries", x => new { x.Series, x.Year });
                });

            migrationBuilder.CreateTable(
                name: "InvoiceDrafts",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Lines = table.Column<string>(type: "jsonb", nullable: false),
                    Warnings = table.Column<string>(type: "jsonb", nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Gross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IssuedInvoiceNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceDrafts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceDrafts_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IssuedInvoices",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    DraftId = table.Column<long>(type: "bigint", nullable: false),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Gross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Vat = table.Column<string>(type: "jsonb", nullable: false),
                    IssuedByTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedByUserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssuedInvoices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IssuedInvoices_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IssuedInvoices_InvoiceDrafts_DraftId",
                        column: x => x.DraftId,
                        principalSchema: "billing",
                        principalTable: "InvoiceDrafts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceId = table.Column<long>(type: "bigint", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LedgerRowIds = table.Column<long[]>(type: "bigint[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvoiceLines_IssuedInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "IssuedInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceDrafts_AccountId_Month",
                schema: "billing",
                table: "InvoiceDrafts",
                columns: new[] { "AccountId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InvoiceId_Position",
                schema: "billing",
                table: "InvoiceLines",
                columns: new[] { "InvoiceId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuedInvoices_AccountId_Month",
                schema: "billing",
                table: "IssuedInvoices",
                columns: new[] { "AccountId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuedInvoices_DraftId",
                schema: "billing",
                table: "IssuedInvoices",
                column: "DraftId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuedInvoices_Number",
                schema: "billing",
                table: "IssuedInvoices",
                column: "Number",
                unique: true);

            migrationBuilder.Sql("""
                CREATE TRIGGER "IssuedInvoices_reject_mutation" BEFORE UPDATE OR DELETE ON billing."IssuedInvoices"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "IssuedInvoices_reject_truncate" BEFORE TRUNCATE ON billing."IssuedInvoices"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "InvoiceLines_reject_mutation" BEFORE UPDATE OR DELETE ON billing."InvoiceLines"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "InvoiceLines_reject_truncate" BEFORE TRUNCATE ON billing."InvoiceLines"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "IssuedInvoices_reject_mutation" ON billing."IssuedInvoices";
                DROP TRIGGER IF EXISTS "IssuedInvoices_reject_truncate" ON billing."IssuedInvoices";
                DROP TRIGGER IF EXISTS "InvoiceLines_reject_mutation" ON billing."InvoiceLines";
                DROP TRIGGER IF EXISTS "InvoiceLines_reject_truncate" ON billing."InvoiceLines";
                """);

            migrationBuilder.DropTable(
                name: "DocumentSeries",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "InvoiceLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "IssuedInvoices",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "InvoiceDrafts",
                schema: "billing");

            migrationBuilder.DropColumn(
                name: "Mode",
                schema: "billing",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "Vat",
                schema: "billing",
                table: "Accounts");
        }
    }
}
