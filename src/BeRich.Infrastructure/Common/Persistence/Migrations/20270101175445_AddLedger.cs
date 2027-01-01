using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BeRich.Infrastructure.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "spending");

            migrationBuilder.CreateTable(
                name: "accounts",
                schema: "spending",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    currency = table.Column<string>(type: "text", nullable: false),
                    opened_on = table.Column<DateOnly>(type: "date", nullable: false),
                    is_emergency_reserve = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts", x => x.id);
                    table.CheckConstraint("ck_accounts_currency", "currency = 'BRL'");
                    table.CheckConstraint("ck_accounts_emergency_reserve", "NOT (is_emergency_reserve AND type = 'benefit')");
                    table.CheckConstraint("ck_accounts_type", "type IN ('checking', 'savings', 'cash', 'benefit')");
                });

            migrationBuilder.CreateTable(
                name: "categories",
                schema: "spending",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_essential = table.Column<bool>(type: "boolean", nullable: false),
                    accepts_benefit = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categories", x => x.id);
                    table.CheckConstraint("ck_categories_kind", "kind IN ('expense', 'income', 'equity')");
                    table.ForeignKey(
                        name: "fk_categories_categories",
                        column: x => x.parent_id,
                        principalSchema: "spending",
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transactions",
                schema: "spending",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateOnly>(type: "date", nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    source = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transactions", x => x.id);
                    table.CheckConstraint("ck_transactions_kind", "kind IN ('expense', 'income', 'refund', 'transfer', 'opening')");
                    table.CheckConstraint("ck_transactions_source", "source IN ('manual', 'import', 'recurrence', 'investments', 'lending')");
                });

            migrationBuilder.CreateTable(
                name: "entries",
                schema: "spending",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<decimal>(type: "numeric(19,2)", precision: 19, scale: 2, nullable: false),
                    transaction_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entries", x => x.id);
                    table.CheckConstraint("ck_entries_account_or_category", "num_nonnulls(account_id, category_id) = 1");
                    table.CheckConstraint("ck_entries_amount", "amount <> 0");
                    table.ForeignKey(
                        name: "fk_entries_accounts",
                        column: x => x.account_id,
                        principalSchema: "spending",
                        principalTable: "accounts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_entries_categories",
                        column: x => x.category_id,
                        principalSchema: "spending",
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_entries_transactions",
                        column: x => x.transaction_id,
                        principalSchema: "spending",
                        principalTable: "transactions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categories_parent_id",
                schema: "spending",
                table: "categories",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_entries_account_id_transaction_id",
                schema: "spending",
                table: "entries",
                columns: new[] { "account_id", "transaction_id" });

            migrationBuilder.CreateIndex(
                name: "ix_entries_category_id_transaction_id",
                schema: "spending",
                table: "entries",
                columns: new[] { "category_id", "transaction_id" });

            migrationBuilder.CreateIndex(
                name: "ix_entries_transaction_id",
                schema: "spending",
                table: "entries",
                column: "transaction_id");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_occurred_on_id",
                schema: "spending",
                table: "transactions",
                columns: new[] { "occurred_on", "id" },
                descending: new[] { true, false });

            // 2.1: the entries of every transaction touched add up to zero. Deferred, because the
            // entries are written one at a time. The message carries no amounts: it can reach the logs.
            migrationBuilder.Sql(
                """
                CREATE FUNCTION spending.check_entries_sum() RETURNS trigger
                LANGUAGE plpgsql
                SET search_path = pg_catalog
                AS $$
                DECLARE
                    old_transaction uuid;
                    new_transaction uuid;
                BEGIN
                    IF TG_OP <> 'INSERT' THEN
                        old_transaction := OLD.transaction_id;
                    END IF;

                    IF TG_OP <> 'DELETE' THEN
                        new_transaction := NEW.transaction_id;
                    END IF;

                    IF EXISTS (
                        SELECT 1
                        FROM spending.entries
                        WHERE transaction_id IN (old_transaction, new_transaction)
                        GROUP BY transaction_id
                        HAVING sum(amount) <> 0)
                    THEN
                        RAISE EXCEPTION 'The entries of a transaction must add up to zero.'
                            USING ERRCODE = 'check_violation', CONSTRAINT = 'ct_entries_zero_sum';
                    END IF;

                    RETURN NULL;
                END
                $$;
                """);
            migrationBuilder.Sql(
                """
                CREATE CONSTRAINT TRIGGER ct_entries_zero_sum
                AFTER INSERT OR UPDATE OR DELETE ON spending.entries
                DEFERRABLE INITIALLY DEFERRED
                FOR EACH ROW EXECUTE FUNCTION spending.check_entries_sum();
                """);

            // docs/security.md: berich_app never deletes, and only edits what can change in a transaction.
            migrationBuilder.Sql("GRANT USAGE ON SCHEMA spending TO berich_app;");
            migrationBuilder.Sql("GRANT SELECT, INSERT ON spending.accounts, spending.categories, spending.transactions, spending.entries TO berich_app;");
            migrationBuilder.Sql("GRANT UPDATE ON spending.accounts, spending.categories TO berich_app;");
            migrationBuilder.Sql("GRANT UPDATE (description, notes) ON spending.transactions TO berich_app;");
            migrationBuilder.Sql("GRANT UPDATE (category_id) ON spending.entries TO berich_app;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("REVOKE USAGE ON SCHEMA spending FROM berich_app;");

            migrationBuilder.DropTable(
                name: "entries",
                schema: "spending");

            migrationBuilder.DropTable(
                name: "accounts",
                schema: "spending");

            migrationBuilder.DropTable(
                name: "categories",
                schema: "spending");

            migrationBuilder.DropTable(
                name: "transactions",
                schema: "spending");

            // The trigger goes away with its table; the function does not.
            migrationBuilder.Sql("DROP FUNCTION spending.check_entries_sum();");
        }
    }
}
