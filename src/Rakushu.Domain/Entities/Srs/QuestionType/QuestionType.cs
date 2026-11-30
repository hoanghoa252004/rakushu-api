using Rakushu.Domain.Common;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Domain.Entities.Srs.QuestionType;

public sealed class QuestionType : AggregateRoot<QuestionTypeId>
{
	public string Code { get; private set; } = null!;
	public string Name { get; private set; } = null!;
	public string? Description { get; private set; }
	public int ExpectedDurationSeconds { get; private set; } = 15;
	public QuestionAnswerMode AnswerMode { get; private set; } = QuestionAnswerMode.MultipleChoice;
	public QuestionSrsStage SrsStage { get; private set; } = QuestionSrsStage.Recognition;
	public bool IsActive { get; private set; }

	public bool IsTyping => AnswerMode == QuestionAnswerMode.Typing;

	public DateTimeOffset CreatedAt { get; private set; }
	public DateTimeOffset UpdatedAt { get; private set; }

	private QuestionType() { }
	private QuestionType(QuestionTypeId id) : base(id) { }

	public static Result<QuestionType> Create(
		string code,
		string name,
		string? description,
		DateTimeOffset now,
		bool isActive = true,
		int expectedDurationSeconds = 15,
		QuestionAnswerMode answerMode = QuestionAnswerMode.MultipleChoice,
		QuestionSrsStage srsStage = QuestionSrsStage.Recognition)
	{
		var validation = ValidateCode(code);
		if (validation.IsFailure)
		{
			return Result.Failure<QuestionType>(validation.Error);
		}

		var detailsValidation = ValidateDetails(name, description, expectedDurationSeconds);
		if (detailsValidation.IsFailure)
		{
			return Result.Failure<QuestionType>(detailsValidation.Error);
		}

		return Result.Success(new QuestionType(QuestionTypeId.Create())
		{
			Code = code.Trim().ToUpperInvariant(),
			Name = name.Trim(),
			Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
			ExpectedDurationSeconds = expectedDurationSeconds,
			AnswerMode = answerMode,
			SrsStage = srsStage,
			IsActive = isActive,
			CreatedAt = now,
			UpdatedAt = now
		});
	}

	public Result Update(
		string name,
		string? description,
		int expectedDurationSeconds,
		bool isActive,
		DateTimeOffset now,
		QuestionAnswerMode? answerMode = null,
		QuestionSrsStage? srsStage = null)
	{
		var validation = ValidateDetails(name, description, expectedDurationSeconds);
		if (validation.IsFailure)
		{
			return validation;
		}

		Name = name.Trim();
		Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
		ExpectedDurationSeconds = expectedDurationSeconds;
		if (answerMode.HasValue)
		{
			AnswerMode = answerMode.Value;
		}
		if (srsStage.HasValue)
		{
			SrsStage = srsStage.Value;
		}
		IsActive = isActive;
		UpdatedAt = now;

		return Result.Success();
	}

	public void Deactivate(DateTimeOffset now)
	{
		IsActive = false;
		UpdatedAt = now;
	}

	public void Activate(DateTimeOffset now)
	{
		IsActive = true;
		UpdatedAt = now;
	}

	private static Result ValidateCode(string code)
	{
		if (string.IsNullOrWhiteSpace(code))
		{
			return Result.Failure(QuestionTypeErrors.EmptyCode);
		}

		if (code.Trim().Length > 50)
		{
			return Result.Failure(QuestionTypeErrors.CodeTooLong);
		}

		return Result.Success();
	}

	private static Result ValidateDetails(string name, string? description, int expectedDurationSeconds)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return Result.Failure(QuestionTypeErrors.EmptyName);
		}

		if (name.Trim().Length > 100)
		{
			return Result.Failure(QuestionTypeErrors.NameTooLong);
		}

		if (!string.IsNullOrWhiteSpace(description) && description.Trim().Length > 500)
		{
			return Result.Failure(QuestionTypeErrors.DescriptionTooLong);
		}

		if (expectedDurationSeconds <= 0)
		{
			return Result.Failure(QuestionTypeErrors.InvalidExpectedDuration);
		}

		return Result.Success();
	}
}
