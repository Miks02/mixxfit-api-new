using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261221104728_AddOptionalRelationInWeightEntriesForWeightGoals : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "WeightGoalId",
            table: "WeightEntries",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_WeightEntries_WeightGoalId",
            table: "WeightEntries",
            column: "WeightGoalId");

        migrationBuilder.AddForeignKey(
            name: "FK_WeightEntries_WeightGoals_WeightGoalId",
            table: "WeightEntries",
            column: "WeightGoalId",
            principalTable: "WeightGoals",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_WeightEntries_WeightGoals_WeightGoalId",
            table: "WeightEntries");

        migrationBuilder.DropIndex(
            name: "IX_WeightEntries_WeightGoalId",
            table: "WeightEntries");

        migrationBuilder.DropColumn(
            name: "WeightGoalId",
            table: "WeightEntries");
    }
}
