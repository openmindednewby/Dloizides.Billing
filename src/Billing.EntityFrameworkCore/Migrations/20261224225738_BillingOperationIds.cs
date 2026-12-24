using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingOperationIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OperationId",
                schema: "billing",
                table: "PaymentRecords",
                type: "uuid",
                nullable: false,
                defaultValueSql: "gen_random_uuid()");

            migrationBuilder.AddColumn<Guid>(
                name: "OperationId",
                schema: "billing",
                table: "CreditNotes",
                type: "uuid",
                nullable: false,
                defaultValueSql: "gen_random_uuid()");

            migrationBuilder.AddColumn<Guid>(
                name: "OperationId",
                schema: "billing",
                table: "AccessHoldEvents",
                type: "uuid",
                nullable: false,
                defaultValueSql: "gen_random_uuid()");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_OperationId",
                schema: "billing",
                table: "PaymentRecords",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditNotes_OperationId",
                schema: "billing",
                table: "CreditNotes",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccessHoldEvents_OperationId",
                schema: "billing",
                table: "AccessHoldEvents",
                column: "OperationId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_OperationId",
                schema: "billing",
                table: "PaymentRecords");

            migrationBuilder.DropIndex(
                name: "IX_CreditNotes_OperationId",
                schema: "billing",
                table: "CreditNotes");

            migrationBuilder.DropIndex(
                name: "IX_AccessHoldEvents_OperationId",
                schema: "billing",
                table: "AccessHoldEvents");

            migrationBuilder.DropColumn(
                name: "OperationId",
                schema: "billing",
                table: "PaymentRecords");

            migrationBuilder.DropColumn(
                name: "OperationId",
                schema: "billing",
                table: "CreditNotes");

            migrationBuilder.DropColumn(
                name: "OperationId",
                schema: "billing",
                table: "AccessHoldEvents");
        }
    }
}
