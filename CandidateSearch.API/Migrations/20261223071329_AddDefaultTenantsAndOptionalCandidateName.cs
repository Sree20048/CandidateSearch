using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace CandidateSearch.API.Migrations;

/// <inheritdoc />
public partial class _20261223071329_AddDefaultTenantsAndOptionalCandidateName : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "candidates",
            type: "character varying(150)",
            maxLength: 150,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(150)",
            oldMaxLength: 150);

        migrationBuilder.InsertData(
            table: "tenants",
            columns: new[] { "Id", "created_at", "IsActive", "Name" },
            values: new object[,]
            {
                { 1, new DateTime(2026, 12, 23, 0, 0, 0, 0, DateTimeKind.Utc), true, "Default" },
                { 2, new DateTime(2026, 12, 23, 0, 0, 0, 0, DateTimeKind.Utc), true, "Tenant Two" }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            table: "tenants",
            keyColumn: "Id",
            keyValue: 1);

        migrationBuilder.DeleteData(
            table: "tenants",
            keyColumn: "Id",
            keyValue: 2);

        migrationBuilder.AlterColumn<string>(
            name: "Name",
            table: "candidates",
            type: "character varying(150)",
            maxLength: 150,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(150)",
            oldMaxLength: 150,
            oldNullable: true);
    }
}
