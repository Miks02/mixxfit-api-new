using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261219105159_AddANameForUniquePartialIndexInWeightGoals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_WeightGoal_TargetWeightByGoalType",
            table: "WeightGoals");

        migrationBuilder.RenameIndex(
            name: "IX_WeightGoals_FitnessProfileId",
            table: "WeightGoals",
            newName: "IX_WeightGoal_OneActivePerProfile");

        migrationBuilder.AddCheckConstraint(
            name: "CK_WeightGoal_TargetWeightPerGoalType",
            table: "WeightGoals",
            sql: "(\"GoalType\" = 'Lose' AND \"TargetWeight\" < \"StartingWeight\")\nOR (\"GoalType\" = 'Gain' AND \"TargetWeight\" > \"StartingWeight\")\nOR (\"GoalType\" = 'Maintain'\n    AND ABS(\"TargetWeight\" - \"StartingWeight\") <= \"StartingWeight\" * 0.025)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "CK_WeightGoal_TargetWeightPerGoalType",
            table: "WeightGoals");

        migrationBuilder.RenameIndex(
            name: "IX_WeightGoal_OneActivePerProfile",
            table: "WeightGoals",
            newName: "IX_WeightGoals_FitnessProfileId");

        migrationBuilder.AddCheckConstraint(
            name: "CK_WeightGoal_TargetWeightByGoalType",
            table: "WeightGoals",
            sql: "(\"GoalType\" = 'Lose' AND \"TargetWeight\" < \"StartingWeight\")\nOR (\"GoalType\" = 'Gain' AND \"TargetWeight\" > \"StartingWeight\")\nOR (\"GoalType\" = 'Maintain'\n    AND ABS(\"TargetWeight\" - \"StartingWeight\") <= \"StartingWeight\" * 0.025)");
    }
}
