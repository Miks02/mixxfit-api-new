using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261217220514_AddCheckConstraintsAndDeactivatedAtInWeightGoals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "DeactivatedAt",
            table: "WeightGoals",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_WeightGoals_GoalSetAt",
            table: "WeightGoals",
            column: "GoalSetAt");

        migrationBuilder.CreateIndex(
            name: "IX_WeightGoals_GoalStatus",
            table: "WeightGoals",
            column: "GoalStatus");

        migrationBuilder.CreateIndex(
            name: "IX_WeightGoals_GoalType",
            table: "WeightGoals",
            column: "GoalType");

        migrationBuilder.AddCheckConstraint(
            name: "CK_WeightGoal_TargetWeightByGoalType",
            table: "WeightGoals",
            sql: "(\"GoalType\" = 'Lose' AND \"TargetWeight\" < \"StartingWeight\")\nOR (\"GoalType\" = 'Gain' AND \"TargetWeight\" > \"StartingWeight\")\nOR (\"GoalType\" = 'Maintain'\n    AND ABS(\"TargetWeight\" - \"StartingWeight\") <= \"StartingWeight\" * 0.025)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WeightGoals_GoalSetAt",
            table: "WeightGoals");

        migrationBuilder.DropIndex(
            name: "IX_WeightGoals_GoalStatus",
            table: "WeightGoals");

        migrationBuilder.DropIndex(
            name: "IX_WeightGoals_GoalType",
            table: "WeightGoals");

        migrationBuilder.DropCheckConstraint(
            name: "CK_WeightGoal_TargetWeightByGoalType",
            table: "WeightGoals");

        migrationBuilder.DropColumn(
            name: "DeactivatedAt",
            table: "WeightGoals");
    }
}
