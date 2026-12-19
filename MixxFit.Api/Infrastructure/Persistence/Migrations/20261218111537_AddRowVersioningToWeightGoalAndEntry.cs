using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261218111537_AddRowVersioningToWeightGoalAndEntry : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "WeightGoals",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.AddColumn<uint>(
            name: "xmin",
            table: "WeightEntries",
            type: "xid",
            rowVersion: true,
            nullable: false,
            defaultValue: 0u);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "xmin",
            table: "WeightGoals");

        migrationBuilder.DropColumn(
            name: "xmin",
            table: "WeightEntries");
    }
}
