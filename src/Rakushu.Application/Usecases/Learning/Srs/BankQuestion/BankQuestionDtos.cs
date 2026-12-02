using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion;

public sealed record QuestionAnswerDto(
	string Id,
	string Text);

public sealed record BankQuestionChoiceDto(
	string Id,
	string Text);

public sealed record BankQuestionSummaryDto(
	Guid Id,
	Guid MeaningId,
	string? Expression,
	string? Meaning,
	Guid QuestionTypeId,
	string? QuestionTypeCode,
	string Question,
	bool IsActive,
	QuestionStatus Status,
	QuestionSourceType SourceType,
	DateTimeOffset CreatedAt,
	string MediaType = "NONE",
	string? MediaUrl = null,
	QuestionMediaMetadataDto? MediaMetadata = null);

public sealed record BankQuestionDetailDto(
	Guid Id,
	Guid MeaningId,
	string? Expression,
	string? Meaning,
	Guid QuestionTypeId,
	string? QuestionTypeCode,
	string Question,
	IReadOnlyList<QuestionAnswerDto> Answers,
	string CorrectAnswer,
	string? Explanation,
	bool IsActive,
	QuestionStatus Status,
	QuestionSourceType SourceType,
	DateTimeOffset? ReviewedAt,
	DateTimeOffset CreatedAt,
	DateTimeOffset UpdatedAt,
	string MediaType = "NONE",
	string? MediaUrl = null,
	QuestionMediaMetadataDto? MediaMetadata = null,
	QuestionAnswerMode? QuestionTypeAnswerMode = null,
	QuestionSrsStage? QuestionTypeSrsStage = null);

public sealed record BankQuestionReviewItemDto(
	Guid Id,
	Guid MeaningId,
	string? Expression,
	string? Reading,
	string? Meaning,
	string? JlptLevel,
	Guid QuestionTypeId,
	string? QuestionTypeCode,
	string? QuestionTypeName,
	string Question,
	bool IsActive,
	QuestionStatus Status,
	QuestionSourceType SourceType,
	string MediaType,
	DateTimeOffset CreatedAt);

public sealed record BankQuestionReviewQueueResponseDto(
	int TotalCount,
	int Page,
	int PageSize,
	int TotalPages,
	IReadOnlyList<BankQuestionReviewItemDto> Items);
