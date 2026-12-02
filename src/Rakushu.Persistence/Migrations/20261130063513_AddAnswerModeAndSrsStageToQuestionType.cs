using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rakushu.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAnswerModeAndSrsStageToQuestionType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "answer_mode",
                schema: "srs",
                table: "question_types",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "MultipleChoice");

            migrationBuilder.AddColumn<string>(
                name: "srs_stage",
                schema: "srs",
                table: "question_types",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Recognition");

            migrationBuilder.Sql("""
                UPDATE srs.question_types
                SET answer_mode = 'Typing', srs_stage = 'Production'
                WHERE UPPER(code) IN ('TYPE_READING', 'AUDIO_DICTATION', 'TYPE_MEANING');

                UPDATE srs.question_types
                SET answer_mode = 'MultipleChoice', srs_stage = 'Contextual'
                WHERE UPPER(code) IN ('READING_TO_KANJI', 'TEXT_CLOZE', 'VIDEO_CLOZE');

                UPDATE srs.question_types
                SET answer_mode = 'MultipleChoice', srs_stage = 'Recognition'
                WHERE UPPER(code) IN ('WORD_TO_MEANING', 'KANJI_TO_READING');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "answer_mode",
                schema: "srs",
                table: "question_types");

            migrationBuilder.DropColumn(
                name: "srs_stage",
                schema: "srs",
                table: "question_types");
        }
    }
}
