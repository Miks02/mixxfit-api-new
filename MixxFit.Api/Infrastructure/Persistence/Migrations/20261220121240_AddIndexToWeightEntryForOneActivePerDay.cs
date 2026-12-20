using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261220121240_AddIndexToWeightEntryForOneActivePerDay : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WeightEntries_FitnessProfileId",
            table: "WeightEntries");

        migrationBuilder.AddColumn<DateOnly>(
            name: "MeasuredDate",
            table: "WeightEntries",
            type: "date",
            nullable: false,
            computedColumnSql: "(\"MeasuredAt\" AT TIME ZONE 'UTC')::date",
            stored: true);

        migrationBuilder.CreateIndex(
            name: "IX_WeightEntries_OnePerDay",
            table: "WeightEntries",
            columns: new[] { "FitnessProfileId", "MeasuredDate" },
            unique: true,
            filter: "\"IsDeleted\" = FALSE");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WeightEntries_OnePerDay",
            table: "WeightEntries");

        migrationBuilder.DropColumn(
            name: "MeasuredDate",
            table: "WeightEntries");

        migrationBuilder.CreateIndex(
            name: "IX_WeightEntries_FitnessProfileId",
            table: "WeightEntries",
            column: "FitnessProfileId");
    }
}
