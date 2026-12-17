using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MixxFit.Api.Migrations;

/// <inheritdoc />
public partial class _20261217114155_AddWeightEntries : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WeightEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                MeasuredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                FitnessProfileId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Weight = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WeightEntries", x => x.Id);
                table.CheckConstraint("CK_WeightEntry_NonNegativeWeight", "\"Weight\" >= 0");
                table.ForeignKey(
                    name: "FK_WeightEntries_FitnessProfiles_FitnessProfileId",
                    column: x => x.FitnessProfileId,
                    principalTable: "FitnessProfiles",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WeightEntries_FitnessProfileId",
            table: "WeightEntries",
            column: "FitnessProfileId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WeightEntries");
    }
}
