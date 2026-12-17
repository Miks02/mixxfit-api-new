using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261217014459_AddFitnessProfiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "FitnessProfiles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                DateOfBirth = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Gender = table.Column<string>(type: "text", nullable: true),
                Height = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FitnessProfiles", x => x.UserId);
                table.ForeignKey(
                    name: "FK_FitnessProfiles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FitnessProfiles");
    }
}
