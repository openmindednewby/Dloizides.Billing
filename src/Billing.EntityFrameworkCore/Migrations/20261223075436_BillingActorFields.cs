using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingActorFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ActorIsParent",
                schema: "billing",
                table: "UsageEvents",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Channel",
                schema: "billing",
                table: "SeatChanges",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "unknown");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActorIsParent",
                schema: "billing",
                table: "UsageEvents");

            migrationBuilder.DropColumn(
                name: "Channel",
                schema: "billing",
                table: "SeatChanges");
        }
    }
}
