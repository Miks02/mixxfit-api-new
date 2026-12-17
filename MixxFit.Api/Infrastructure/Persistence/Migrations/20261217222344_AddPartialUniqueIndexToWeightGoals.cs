using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261217222344_AddPartialUniqueIndexToWeightGoals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WeightGoals_FitnessProfileId",
            table: "WeightGoals");

        migrationBuilder.CreateIndex(
            name: "IX_WeightGoals_FitnessProfileId",
            table: "WeightGoals",
            column: "FitnessProfileId",
            unique: true,
            filter: "\"GoalStatus\" = 'InProgress' AND \"IsDeleted\" = FALSE");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WeightGoals_FitnessProfileId",
            table: "WeightGoals");

        migrationBuilder.CreateIndex(
            name: "IX_WeightGoals_FitnessProfileId",
            table: "WeightGoals",
            column: "FitnessProfileId");
    }
}
