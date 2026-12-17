using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261217120259_AddWeightGoals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WeightGoals",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GoalSetAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                GoalType = table.Column<string>(type: "text", nullable: false),
                FitnessProfileId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                StartingWeight = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: false),
                TargetWeight = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WeightGoals", x => x.Id);
                table.ForeignKey(
                    name: "FK_WeightGoals_FitnessProfiles_FitnessProfileId",
                    column: x => x.FitnessProfileId,
                    principalTable: "FitnessProfiles",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WeightGoals_FitnessProfileId",
            table: "WeightGoals",
            column: "FitnessProfileId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WeightGoals");
    }
}
