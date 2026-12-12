using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rakushu.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeQuestionMediaSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE srs.questions q
SET media_metadata = CASE
    WHEN qt.code IN ('VIDEO_CLOZE', 'AUDIO_DICTATION')
         AND q.media_metadata IS NOT NULL
         AND jsonb_typeof(q.media_metadata) = 'object'
         AND COALESCE(
             NULLIF(BTRIM(q.media_metadata->>'segmentId'), ''),
             NULLIF(BTRIM(q.media_metadata->>'segment_id'), ''),
             NULLIF(BTRIM(q.media_metadata->>'transcriptSegmentId'), '')
         ) ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
    THEN jsonb_build_object(
        'segmentId',
        LOWER(COALESCE(
            NULLIF(BTRIM(q.media_metadata->>'segmentId'), ''),
            NULLIF(BTRIM(q.media_metadata->>'segment_id'), ''),
            NULLIF(BTRIM(q.media_metadata->>'transcriptSegmentId'), '')
        ))
    )
    ELSE NULL
END
FROM srs.question_types qt
WHERE q.question_type_id = qt.id;

UPDATE srs.questions q
SET status = 'Draft',
    is_active = FALSE,
    media_metadata = NULL
FROM srs.question_types qt
WHERE q.question_type_id = qt.id
  AND qt.code IN ('VIDEO_CLOZE', 'AUDIO_DICTATION')
  AND q.media_metadata IS NULL;

UPDATE srs.quiz_items qi
SET media_metadata = CASE
    WHEN qi.media_metadata IS NOT NULL
         AND jsonb_typeof(qi.media_metadata) = 'object'
         AND COALESCE(
             NULLIF(BTRIM(qi.media_metadata->>'segmentId'), ''),
             NULLIF(BTRIM(qi.media_metadata->>'segment_id'), ''),
             NULLIF(BTRIM(qi.media_metadata->>'transcriptSegmentId'), '')
         ) ~* '^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$'
    THEN jsonb_build_object(
        'segmentId',
        LOWER(COALESCE(
            NULLIF(BTRIM(qi.media_metadata->>'segmentId'), ''),
            NULLIF(BTRIM(qi.media_metadata->>'segment_id'), ''),
            NULLIF(BTRIM(qi.media_metadata->>'transcriptSegmentId'), '')
        ))
    )
    ELSE NULL
END;
");

            migrationBuilder.DropColumn(
                name: "media_type",
                schema: "srs",
                table: "quiz_items");

            migrationBuilder.DropColumn(
                name: "media_url",
                schema: "srs",
                table: "quiz_items");

            migrationBuilder.DropColumn(
                name: "media_type",
                schema: "srs",
                table: "questions");

            migrationBuilder.DropColumn(
                name: "media_url",
                schema: "srs",
                table: "questions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "media_type",
                schema: "srs",
                table: "quiz_items",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "NONE");

            migrationBuilder.AddColumn<string>(
                name: "media_url",
                schema: "srs",
                table: "quiz_items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "media_type",
                schema: "srs",
                table: "questions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "NONE");

            migrationBuilder.AddColumn<string>(
                name: "media_url",
                schema: "srs",
                table: "questions",
                type: "text",
                nullable: true);

            migrationBuilder.Sql(@"
UPDATE srs.questions q
SET media_type = CASE qt.code
    WHEN 'VIDEO_CLOZE' THEN 'VIDEO'
    WHEN 'AUDIO_DICTATION' THEN 'AUDIO'
    ELSE 'NONE'
END
FROM srs.question_types qt
WHERE q.question_type_id = qt.id;

UPDATE srs.quiz_items qi
SET media_type = CASE qt.code
    WHEN 'VIDEO_CLOZE' THEN 'VIDEO'
    WHEN 'AUDIO_DICTATION' THEN 'AUDIO'
    ELSE 'NONE'
END
FROM srs.questions q
JOIN srs.question_types qt ON q.question_type_id = qt.id
WHERE qi.question_id = q.id;
");
        }
    }
}
