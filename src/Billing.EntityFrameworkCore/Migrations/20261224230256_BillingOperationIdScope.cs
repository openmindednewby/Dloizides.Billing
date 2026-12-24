using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingOperationIdScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_AccountId",
                schema: "billing",
                table: "PaymentRecords");

            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_OperationId",
                schema: "billing",
                table: "PaymentRecords");

            migrationBuilder.DropIndex(
                name: "IX_CreditNotes_AccountId",
                schema: "billing",
                table: "CreditNotes");

            migrationBuilder.DropIndex(
                name: "IX_CreditNotes_OperationId",
                schema: "billing",
                table: "CreditNotes");

            migrationBuilder.DropIndex(
                name: "IX_AccessHoldEvents_OperationId",
                schema: "billing",
                table: "AccessHoldEvents");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_AccountId_OperationId",
                schema: "billing",
                table: "PaymentRecords",
                columns: new[] { "AccountId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditNotes_AccountId_OperationId",
                schema: "billing",
                table: "CreditNotes",
                columns: new[] { "AccountId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccessHoldEvents_AccountId_Kind_OperationId",
                schema: "billing",
                table: "AccessHoldEvents",
                columns: new[] { "AccountId", "Kind", "OperationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_AccountId_OperationId",
                schema: "billing",
                table: "PaymentRecords");

            migrationBuilder.DropIndex(
                name: "IX_CreditNotes_AccountId_OperationId",
                schema: "billing",
                table: "CreditNotes");

            migrationBuilder.DropIndex(
                name: "IX_AccessHoldEvents_AccountId_Kind_OperationId",
                schema: "billing",
                table: "AccessHoldEvents");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_AccountId",
                schema: "billing",
                table: "PaymentRecords",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_OperationId",
                schema: "billing",
                table: "PaymentRecords",
                column: "OperationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CreditNotes_AccountId",
                schema: "billing",
                table: "CreditNotes",
                column: "AccountId");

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
    }
}
