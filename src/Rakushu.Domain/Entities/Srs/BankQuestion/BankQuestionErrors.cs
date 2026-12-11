using Rakushu.Domain.Common.Errors;

namespace Rakushu.Domain.Entities.Srs.BankQuestion;

public static class BankQuestionErrors
{
	public static readonly Error NotFound = Error.NotFound(
		"BANK_QUESTION.NOT_FOUND", "The bank question was not found.");

	public static readonly Error DuplicateQuestion = Error.Conflict(
		"BANK_QUESTION.DUPLICATE", "A question with the same text and type already exists for this vocabulary meaning.");

	public static readonly Error InvalidMeaning = Error.Validation(
		"BANK_QUESTION.INVALID_MEANING", "Knowledge meaning ID cannot be empty.");

	public static readonly Error InvalidType = Error.Validation(
		"BANK_QUESTION.INVALID_TYPE", "Question type ID cannot be empty.");

	public static readonly Error EmptyPrompt = Error.Validation(
		"BANK_QUESTION.EMPTY_PROMPT", "Question prompt cannot be empty.");

	public static readonly Error EmptyCorrectChoice = Error.Validation(
		"BANK_QUESTION.EMPTY_CORRECT_CHOICE", "Correct choice ID cannot be empty.");

	public static readonly Error ChoiceNotFound = Error.Validation(
		"BANK_QUESTION.CHOICE_NOT_FOUND", "The correct choice ID does not exist in the choices list.");

	public static readonly Error DuplicateChoiceId = Error.Validation(
		"BANK_QUESTION.DUPLICATE_CHOICE_ID", "Answer choice IDs must be unique.");

	public static readonly Error DuplicateChoiceText = Error.Validation(
		"BANK_QUESTION.DUPLICATE_CHOICE_TEXT", "Answer choices cannot have identical text.");

	public static readonly Error MeaningNotFound = Error.NotFound(
		"BANK_QUESTION.MEANING_NOT_FOUND", "The specified knowledge meaning does not exist.");

	public static readonly Error QuestionTypeNotFound = Error.NotFound(
		"BANK_QUESTION.QUESTION_TYPE_NOT_FOUND", "The specified question type does not exist.");

	public static readonly Error QuestionTypeInactive = Error.Validation(
		"BANK_QUESTION.QUESTION_TYPE_INACTIVE", "Cannot create a question under an inactive question type.");

	public static readonly Error ChoicesRequiredForMultipleChoice = Error.Validation(
		"BANK_QUESTION.CHOICES_REQUIRED", "Multiple-choice questions require at least 2 answer choices.");

	public static readonly Error AlreadyArchived = Error.Validation(
		"BANK_QUESTION.ALREADY_ARCHIVED", "This bank question has been archived (soft-deleted) and cannot be modified or published.");

	public static readonly Error CannotDeleteLastQuestion = Error.Validation(
		"BANK_QUESTION.CANNOT_DELETE_LAST_QUESTION",
		"Cannot delete the last published active question of this meaning while its knowledge unit is active. Add another question or deactivate the knowledge unit first.");

	public static readonly Error MediaSegmentRequired = Error.Validation(
		"BANK_QUESTION.MEDIA_SEGMENT_REQUIRED", "Media questions (VIDEO_CLOZE, AUDIO_DICTATION) require a valid transcript segment ID.");

	public static readonly Error MediaSegmentNotFound = Error.NotFound(
		"BANK_QUESTION.MEDIA_SEGMENT_NOT_FOUND", "The specified transcript segment was not found or does not belong to a published curated video.");
}
