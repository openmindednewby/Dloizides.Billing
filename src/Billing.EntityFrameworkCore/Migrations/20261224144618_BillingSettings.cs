using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BillingSettings",
                schema: "billing",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ValueJson = table.Column<string>(type: "jsonb", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    Scope = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: true),
                    SetByTenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    SetByUserId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BillingSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BillingSettings_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "billing",
                        principalTable: "Accounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BillingSettings_AccountId",
                schema: "billing",
                table: "BillingSettings",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_BillingSettings_Key_EffectiveFrom",
                schema: "billing",
                table: "BillingSettings",
                columns: new[] { "Key", "EffectiveFrom" });

            migrationBuilder.Sql("""
                CREATE TRIGGER "BillingSettings_reject_mutation" BEFORE UPDATE OR DELETE ON billing."BillingSettings"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "BillingSettings_reject_truncate" BEFORE TRUNCATE ON billing."BillingSettings"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "BillingSettings_reject_mutation" ON billing."BillingSettings";
                DROP TRIGGER IF EXISTS "BillingSettings_reject_truncate" ON billing."BillingSettings";
                """);

            migrationBuilder.DropTable(
                name: "BillingSettings",
                schema: "billing");
        }
    }
}
