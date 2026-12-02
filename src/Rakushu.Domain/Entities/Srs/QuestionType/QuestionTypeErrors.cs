using Rakushu.Domain.Common.Errors;

namespace Rakushu.Domain.Entities.Srs.QuestionType;

public static class QuestionTypeErrors
{
	public static readonly Error NotFound = Error.NotFound(
		"QUESTION_TYPE.NOT_FOUND", "The question type was not found.");

	public static readonly Error EmptyCode = Error.Validation(
		"QUESTION_TYPE.EMPTY_CODE", "Question type code cannot be empty.");

	public static readonly Error CodeTooLong = Error.Validation(
		"QUESTION_TYPE.CODE_TOO_LONG", "Question type code must not exceed 50 characters.");

	public static readonly Error EmptyName = Error.Validation(
		"QUESTION_TYPE.EMPTY_NAME", "Question type name cannot be empty.");

	public static readonly Error NameTooLong = Error.Validation(
		"QUESTION_TYPE.NAME_TOO_LONG", "Question type name must not exceed 100 characters.");

	public static readonly Error DescriptionTooLong = Error.Validation(
		"QUESTION_TYPE.DESCRIPTION_TOO_LONG", "Question type description must not exceed 500 characters.");

	public static readonly Error InvalidExpectedDuration = Error.Validation(
		"QUESTION_TYPE.INVALID_EXPECTED_DURATION", "Expected duration must be greater than 0 seconds.");

	public static readonly Error DuplicateCode = Error.Conflict(
		"QUESTION_TYPE.DUPLICATE_CODE", "A question type with this code already exists.");

	public static readonly Error IsInUse = Error.Conflict(
		"QUESTION_TYPE.IN_USE", "Cannot delete a question type that is referenced by questions in the question bank. Deactivate it instead.");

	public static readonly Error AnswerModeInUse = Error.Conflict(
		"QUESTION_TYPE.ANSWER_MODE_IN_USE", "Cannot change answer mode of a question type that already has questions in the question bank.");
}
