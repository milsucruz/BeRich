using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BeRich.Infrastructure.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "app");

            migrationBuilder.CreateTable(
                name: "audit_log",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor = table.Column<string>(type: "text", nullable: false),
                    action = table.Column<string>(type: "text", nullable: false),
                    entity = table.Column<string>(type: "text", nullable: false),
                    entity_id = table.Column<string>(type: "text", nullable: false),
                    changes = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                });

            // B7: berich_app only gets what each migration grants explicitly.
            // audit_log accepts inserts and reads only; the migrations history gets no grant at all.
            migrationBuilder.Sql("GRANT USAGE ON SCHEMA app TO berich_app;");
            migrationBuilder.Sql("GRANT SELECT, INSERT ON app.audit_log TO berich_app;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("REVOKE USAGE ON SCHEMA app FROM berich_app;");

            migrationBuilder.DropTable(
                name: "audit_log",
                schema: "app");
        }
    }
}
