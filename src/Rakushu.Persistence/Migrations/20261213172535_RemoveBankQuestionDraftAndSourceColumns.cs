using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rakushu.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveBankQuestionDraftAndSourceColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DELETE FROM srs.questions q
                WHERE q.status = 'Draft'
                  AND NOT EXISTS (SELECT 1 FROM srs.quiz_items qi WHERE qi.question_id = q.id)
                  AND NOT EXISTS (SELECT 1 FROM report.reports r WHERE r.target_type = 'BankQuestion' AND r.target_id = q.id)
                  AND NOT EXISTS (SELECT 1 FROM report.issue_details d WHERE d.target_type = 'BankQuestion' AND d.target_id = q.id);

                UPDATE srs.questions
                SET is_active = FALSE
                WHERE status = 'Draft';
                """);

            migrationBuilder.DropIndex(
                name: "ix_questions_knowledge_meaning_id_status_is_active",
                schema: "srs",
                table: "questions");

            migrationBuilder.DropIndex(
                name: "ix_questions_source_type",
                schema: "srs",
                table: "questions");

            migrationBuilder.DropIndex(
                name: "ix_questions_status",
                schema: "srs",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                schema: "srs",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "source_type",
                schema: "srs",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "status",
                schema: "srs",
                table: "questions");

            migrationBuilder.CreateIndex(
                name: "ix_questions_knowledge_meaning_id_is_active",
                schema: "srs",
                table: "questions",
                columns: new[] { "knowledge_meaning_id", "is_active" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_questions_knowledge_meaning_id_is_active",
                schema: "srs",
                table: "questions");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reviewed_at",
                schema: "srs",
                table: "questions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_type",
                schema: "srs",
                table: "questions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Curator");

            migrationBuilder.AddColumn<string>(
                name: "status",
                schema: "srs",
                table: "questions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Published");

            migrationBuilder.CreateIndex(
                name: "ix_questions_knowledge_meaning_id_status_is_active",
                schema: "srs",
                table: "questions",
                columns: new[] { "knowledge_meaning_id", "status", "is_active" });

            migrationBuilder.CreateIndex(
                name: "ix_questions_source_type",
                schema: "srs",
                table: "questions",
                column: "source_type");

            migrationBuilder.CreateIndex(
                name: "ix_questions_status",
                schema: "srs",
                table: "questions",
                column: "status");
        }
    }
}
