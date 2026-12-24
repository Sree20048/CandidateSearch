using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CandidateSearch.API.Migrations;

/// <inheritdoc />
public partial class _20261223070143_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tenants",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_tenants", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<int>(type: "integer", nullable: false),
                Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                PasswordHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_users", x => x.Id);
                table.UniqueConstraint("AK_users_Id_TenantId", x => new { x.Id, x.TenantId });
                table.ForeignKey(
                    name: "FK_users_tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "candidates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                Gender = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                Location = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                Education = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                last_login_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_candidates", x => x.Id);
                table.ForeignKey(
                    name: "FK_candidates_tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_candidates_users_UserId_TenantId",
                    columns: x => new { x.UserId, x.TenantId },
                    principalTable: "users",
                    principalColumns: new[] { "Id", "TenantId" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_candidates_TenantId_created_at",
            table: "candidates",
            columns: new[] { "TenantId", "created_at" });

        migrationBuilder.CreateIndex(
            name: "IX_candidates_TenantId_last_login_at",
            table: "candidates",
            columns: new[] { "TenantId", "last_login_at" });

        migrationBuilder.CreateIndex(
            name: "IX_candidates_TenantId_Location",
            table: "candidates",
            columns: new[] { "TenantId", "Location" });

        migrationBuilder.CreateIndex(
            name: "IX_candidates_UserId_TenantId",
            table: "candidates",
            columns: new[] { "UserId", "TenantId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_users_Email",
            table: "users",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_users_TenantId",
            table: "users",
            column: "TenantId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "candidates");

        migrationBuilder.DropTable(
            name: "users");

        migrationBuilder.DropTable(
            name: "tenants");
    }
}
