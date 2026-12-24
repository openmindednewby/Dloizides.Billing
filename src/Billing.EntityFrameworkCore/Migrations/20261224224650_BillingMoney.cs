using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingMoney : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccessHoldEvents",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Until = table.Column<DateOnly>(type: "date", nullable: true),
                    AtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActorTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccessHoldEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccessHoldEvents_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CreditNotes",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    InvoiceId = table.Column<long>(type: "bigint", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Gross = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Vat = table.Column<string>(type: "jsonb", nullable: false),
                    IssuedByTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedByUserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CreditNotes_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CreditNotes_IssuedInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "IssuedInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentRecords",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceId = table.Column<long>(type: "bigint", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedByTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedByUserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentRecords_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentRecords_IssuedInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "IssuedInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SentReminders",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InvoiceId = table.Column<long>(type: "bigint", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    DaysAfterDue = table.Column<int>(type: "integer", nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SentReminders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SentReminders_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SentReminders_IssuedInvoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "billing",
                        principalTable: "IssuedInvoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CreditNoteLines",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreditNoteId = table.Column<long>(type: "bigint", nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    InvoiceLineId = table.Column<long>(type: "bigint", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitAmount = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Net = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditNoteLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CreditNoteLines_CreditNotes_CreditNoteId",
                        column: x => x.CreditNoteId,
                        principalSchema: "billing",
                        principalTable: "CreditNotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CreditNoteLines_InvoiceLines_InvoiceLineId",
                        column: x => x.InvoiceLineId,
                        principalSchema: "billing",
                        principalTable: "InvoiceLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccessHoldEvents_AccountId_Id",
                schema: "billing",
                table: "AccessHoldEvents",
                columns: new[] { "AccountId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_CreditNoteLines_CreditNoteId_Position",
                schema: "billing",
                table: "CreditNoteLines",
                columns: new[] { "CreditNoteId", "Position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditNoteLines_InvoiceLineId",
                schema: "billing",
                table: "CreditNoteLines",
                column: "InvoiceLineId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditNotes_AccountId",
                schema: "billing",
                table: "CreditNotes",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditNotes_InvoiceId",
                schema: "billing",
                table: "CreditNotes",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_CreditNotes_Number",
                schema: "billing",
                table: "CreditNotes",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_AccountId",
                schema: "billing",
                table: "PaymentRecords",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_InvoiceId",
                schema: "billing",
                table: "PaymentRecords",
                column: "InvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_SentReminders_AccountId",
                schema: "billing",
                table: "SentReminders",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_SentReminders_InvoiceId_DaysAfterDue",
                schema: "billing",
                table: "SentReminders",
                columns: new[] { "InvoiceId", "DaysAfterDue" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE TRIGGER "CreditNotes_reject_mutation" BEFORE UPDATE OR DELETE ON billing."CreditNotes"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "CreditNotes_reject_truncate" BEFORE TRUNCATE ON billing."CreditNotes"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "CreditNoteLines_reject_mutation" BEFORE UPDATE OR DELETE ON billing."CreditNoteLines"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "CreditNoteLines_reject_truncate" BEFORE TRUNCATE ON billing."CreditNoteLines"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "PaymentRecords_reject_mutation" BEFORE UPDATE OR DELETE ON billing."PaymentRecords"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "PaymentRecords_reject_truncate" BEFORE TRUNCATE ON billing."PaymentRecords"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "AccessHoldEvents_reject_mutation" BEFORE UPDATE OR DELETE ON billing."AccessHoldEvents"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "AccessHoldEvents_reject_truncate" BEFORE TRUNCATE ON billing."AccessHoldEvents"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "SentReminders_reject_mutation" BEFORE UPDATE OR DELETE ON billing."SentReminders"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "SentReminders_reject_truncate" BEFORE TRUNCATE ON billing."SentReminders"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "CreditNotes_reject_mutation" ON billing."CreditNotes";
                DROP TRIGGER IF EXISTS "CreditNotes_reject_truncate" ON billing."CreditNotes";
                DROP TRIGGER IF EXISTS "CreditNoteLines_reject_mutation" ON billing."CreditNoteLines";
                DROP TRIGGER IF EXISTS "CreditNoteLines_reject_truncate" ON billing."CreditNoteLines";
                DROP TRIGGER IF EXISTS "PaymentRecords_reject_mutation" ON billing."PaymentRecords";
                DROP TRIGGER IF EXISTS "PaymentRecords_reject_truncate" ON billing."PaymentRecords";
                DROP TRIGGER IF EXISTS "AccessHoldEvents_reject_mutation" ON billing."AccessHoldEvents";
                DROP TRIGGER IF EXISTS "AccessHoldEvents_reject_truncate" ON billing."AccessHoldEvents";
                DROP TRIGGER IF EXISTS "SentReminders_reject_mutation" ON billing."SentReminders";
                DROP TRIGGER IF EXISTS "SentReminders_reject_truncate" ON billing."SentReminders";
                """);

            migrationBuilder.DropTable(
                name: "AccessHoldEvents",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CreditNoteLines",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "PaymentRecords",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "SentReminders",
                schema: "billing");

            migrationBuilder.DropTable(
                name: "CreditNotes",
                schema: "billing");
        }
    }
}
