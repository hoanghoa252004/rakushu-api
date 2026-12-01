using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rakushu.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameCurationAndLearningSchemas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "report");

            migrationBuilder.EnsureSchema(
                name: "tracking");

            migrationBuilder.RenameTable(
                name: "reports",
                schema: "curation",
                newName: "reports",
                newSchema: "report");

            migrationBuilder.RenameTable(
                name: "learner_video_progresses",
                schema: "learning",
                newName: "learner_video_progresses",
                newSchema: "tracking");

            migrationBuilder.RenameTable(
                name: "learner_encountered_learning_units",
                schema: "learning",
                newName: "learner_encountered_learning_units",
                newSchema: "tracking");

            migrationBuilder.RenameTable(
                name: "learner_encounter_events",
                schema: "learning",
                newName: "learner_encounter_events",
                newSchema: "tracking");

            migrationBuilder.RenameTable(
                name: "issue_details",
                schema: "curation",
                newName: "issue_details",
                newSchema: "report");

            migrationBuilder.RenameTable(
                name: "issue_categories",
                schema: "curation",
                newName: "issue_categories",
                newSchema: "report");

            migrationBuilder.Sql("DROP SCHEMA IF EXISTS curation;");

            migrationBuilder.Sql("DROP SCHEMA IF EXISTS learning;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "curation");

            migrationBuilder.EnsureSchema(
                name: "learning");

            migrationBuilder.RenameTable(
                name: "reports",
                schema: "report",
                newName: "reports",
                newSchema: "curation");

            migrationBuilder.RenameTable(
                name: "learner_video_progresses",
                schema: "tracking",
                newName: "learner_video_progresses",
                newSchema: "learning");

            migrationBuilder.RenameTable(
                name: "learner_encountered_learning_units",
                schema: "tracking",
                newName: "learner_encountered_learning_units",
                newSchema: "learning");

            migrationBuilder.RenameTable(
                name: "learner_encounter_events",
                schema: "tracking",
                newName: "learner_encounter_events",
                newSchema: "learning");

            migrationBuilder.RenameTable(
                name: "issue_details",
                schema: "report",
                newName: "issue_details",
                newSchema: "curation");

            migrationBuilder.RenameTable(
                name: "issue_categories",
                schema: "report",
                newName: "issue_categories",
                newSchema: "curation");

            migrationBuilder.Sql("DROP SCHEMA IF EXISTS report;");

            migrationBuilder.Sql("DROP SCHEMA IF EXISTS tracking;");
        }
    }
}
