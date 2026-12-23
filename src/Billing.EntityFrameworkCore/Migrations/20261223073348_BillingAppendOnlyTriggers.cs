using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Billing.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class BillingAppendOnlyTriggers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION billing.reject_mutation() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'billing.% is append-only: % refused', TG_TABLE_NAME, TG_OP
                        USING ERRCODE = 'check_violation';
                END;
                $$;

                CREATE TRIGGER "UsageEvents_reject_mutation" BEFORE UPDATE OR DELETE ON billing."UsageEvents"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "UsageEvents_reject_truncate" BEFORE TRUNCATE ON billing."UsageEvents"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "SeatChanges_reject_mutation" BEFORE UPDATE OR DELETE ON billing."SeatChanges"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "SeatChanges_reject_truncate" BEFORE TRUNCATE ON billing."SeatChanges"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "PriceSchedules_reject_mutation" BEFORE UPDATE OR DELETE ON billing."PriceSchedules"
                    FOR EACH ROW EXECUTE FUNCTION billing.reject_mutation();
                CREATE TRIGGER "PriceSchedules_reject_truncate" BEFORE TRUNCATE ON billing."PriceSchedules"
                    FOR EACH STATEMENT EXECUTE FUNCTION billing.reject_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS "UsageEvents_reject_mutation" ON billing."UsageEvents";
                DROP TRIGGER IF EXISTS "UsageEvents_reject_truncate" ON billing."UsageEvents";
                DROP TRIGGER IF EXISTS "SeatChanges_reject_mutation" ON billing."SeatChanges";
                DROP TRIGGER IF EXISTS "SeatChanges_reject_truncate" ON billing."SeatChanges";
                DROP TRIGGER IF EXISTS "PriceSchedules_reject_mutation" ON billing."PriceSchedules";
                DROP TRIGGER IF EXISTS "PriceSchedules_reject_truncate" ON billing."PriceSchedules";
                DROP FUNCTION IF EXISTS billing.reject_mutation();
                """);
        }
    }
}
