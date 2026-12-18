using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs;

public sealed record SkippedItemDto(string Expression, string? Reading);

public sealed record CreateQuizAttemptResultDto(
	Guid AttemptId,
	IReadOnlyList<SkippedItemDto> SkippedItems);

public static class QuizAnswerHelper
{
	public const string Skip = "SKIP";

	public static bool IsSkip(string? answer)
	{
		if (string.IsNullOrWhiteSpace(answer))
			return false;

		return string.Equals(answer.Trim(), Skip, StringComparison.OrdinalIgnoreCase);
	}

	public static bool IsTypingQuestion(Domain.Entities.Srs.QuestionType.QuestionType? questionType)
	{
		if (questionType is not null)
		{
			return questionType.IsTyping;
		}

		return false;
	}
}

public sealed record QuizOptionDto(string Id, string Text);

public sealed record QuizQuestionDto(
	Guid ItemId,
	Guid SavedItemId,
	int Sequence,
	string Question,
	IReadOnlyList<QuizOptionDto> Choices,
	string? SelectedAnswer,
	int TimeSpentMs,
	Guid? DetailId = null,
	string? QuestionType = null,
	string? CorrectAnswer = null,
	bool? IsCorrect = null,
	int? Quality = null,
	string? Feedback = null,
	string? Explanation = null,
	string? MediaType = null,
	string? MediaUrl = null,
	QuestionMediaMetadataDto? MediaMetadata = null,
	Guid? BankQuestionId = null,
	QuestionAnswerMode? AnswerMode = null,
	string? QuestionTypeName = null);

public sealed record QuizAttemptDetailDto(
	Guid Id,
	string Mode,
	string Status,
	decimal? Score,
	int TotalItems,
	int AnsweredItems,
	int? CorrectItems,
	DateTimeOffset CreatedAt,
	DateTimeOffset ExpiresAt,
	DateTimeOffset? CompletedAt,
	bool IsEvaluated,
	IReadOnlyList<QuizQuestionDto> Questions,
	Guid QuizId = default);

public sealed record QuizAnswerResultDto(
	Guid ItemId,
	Guid SavedItemId,
	int Sequence,
	string Question,
	IReadOnlyList<QuizOptionDto> Choices,
	string? SelectedAnswer,
	string CorrectAnswer,
	bool IsCorrect,
	int TimeSpentMs,
	int Quality,
	string? Feedback,
	string? Explanation,
	string? QuestionType = null,
	string? MediaType = null,
	string? MediaUrl = null,
	QuestionMediaMetadataDto? MediaMetadata = null,
	Guid? BankQuestionId = null,
	QuestionAnswerMode? AnswerMode = null,
	string? QuestionTypeName = null);

public sealed record QuizAttemptResultDto(
	Guid Id,
	Guid QuizId,
	string Mode,
	string Status,
	decimal Score,
	int TotalItems,
	int AnsweredItems,
	int CorrectItems,
	DateTimeOffset CreatedAt,
	DateTimeOffset? CompletedAt,
	bool IsEvaluated,
	IReadOnlyList<QuizAnswerResultDto> Answers);

public sealed record QuizAttemptSummaryDto(
	Guid Id,
	string Mode,
	string Status,
	decimal? Score,
	int TotalItems,
	int AnsweredItems,
	int? CorrectItems,
	DateTimeOffset CreatedAt,
	DateTimeOffset ExpiresAt,
	DateTimeOffset? CompletedAt,
	bool IsEvaluated,
	Guid QuizId = default);
