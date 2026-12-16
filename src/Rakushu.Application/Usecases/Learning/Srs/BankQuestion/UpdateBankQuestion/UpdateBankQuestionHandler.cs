using System.Text.Json;
using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.UpdateBankQuestion;

internal sealed class UpdateBankQuestionHandler : IRequestHandler<UpdateBankQuestionCommand, Result>
{
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;

	public UpdateBankQuestionHandler(
		IBankQuestionRepository bankQuestionRepository,
		ITranscriptRepository transcriptRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_transcriptRepository = transcriptRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
	}

	public async Task<Result> Handle(
		UpdateBankQuestionCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var questionId = BankQuestionId.From(request.Id);
			var question = await _bankQuestionRepository.GetByIdWithDetailsAsync(questionId, cancellationToken);
			if (question is null)
			{
				return Result.Failure(BankQuestionErrors.NotFound);
			}

			// Câu hỏi đã bị xóa mềm (!IsActive) => đã lưu trữ (Archived), khóa chỉ đọc tuyệt đối
			if (!question.IsActive)
			{
				return Result.Failure(BankQuestionErrors.AlreadyArchived);
			}

			string? normalizedMediaMetadata = null;
			if (QuestionMediaHelper.IsMediaQuestionType(question.QuestionType?.Code))
			{
				if (!request.SegmentId.HasValue || request.SegmentId.Value == Guid.Empty)
				{
					return Result.Failure(BankQuestionErrors.MediaSegmentRequired);
				}

				var segmentExists = await _transcriptRepository.SegmentExistsInPublishedCuratedVideoAsync(
					TranscriptSegmentId.From(request.SegmentId.Value),
					cancellationToken);

				if (!segmentExists)
				{
					return Result.Failure(BankQuestionErrors.MediaSegmentNotFound);
				}

				normalizedMediaMetadata = QuestionMediaHelper.BuildMinimalMediaMetadataJson(request.SegmentId);
			}

			string? answersJson = null;
			bool isTyping = question.QuestionType?.AnswerMode == QuestionAnswerMode.Typing;

			if (isTyping)
			{
				answersJson = "[]";
			}
			else if (request.Answers != null && request.Answers.Count > 0)
			{
				if (request.Answers.Count < 2)
				{
					return Result.Failure(BankQuestionErrors.ChoicesRequiredForMultipleChoice);
				}

				bool correctAnswerExists = request.Answers.Any(c =>
					string.Equals(c.Id.Trim(), request.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase) ||
					string.Equals(c.Text.Trim(), request.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase));

				if (!correctAnswerExists)
				{
					return Result.Failure(BankQuestionErrors.ChoiceNotFound);
				}

				bool duplicateChoiceIds = request.Answers
					.GroupBy(c => c.Id.Trim(), StringComparer.OrdinalIgnoreCase)
					.Any(g => g.Count() > 1);

				if (duplicateChoiceIds)
				{
					return Result.Failure(BankQuestionErrors.DuplicateChoiceId);
				}

				bool duplicateChoiceTexts = request.Answers
					.GroupBy(c => c.Text.Trim(), StringComparer.OrdinalIgnoreCase)
					.Any(g => g.Count() > 1);

				if (duplicateChoiceTexts)
				{
					return Result.Failure(BankQuestionErrors.DuplicateChoiceText);
				}

				var answersPayload = request.Answers.Select(c => new
				{
					id = c.Id.Trim(),
					text = c.Text.Trim()
				});

				answersJson = JsonSerializer.Serialize(answersPayload);
			}
			else if (request.Answers != null && request.Answers.Count == 0)
			{
				return Result.Failure(BankQuestionErrors.ChoicesRequiredForMultipleChoice);
			}

			bool isDuplicate = await _bankQuestionRepository.ExistsDuplicateAsync(
				question.KnowledgeMeaningId,
				question.QuestionTypeId.Value,
				request.Question,
				excludeId: questionId,
				cancellationToken: cancellationToken);

			if (isDuplicate)
			{
				return Result.Failure(BankQuestionErrors.DuplicateQuestion);
			}

			var now = _systemClock.UtcNow;

			question.Update(
				request.Question,
				answersJson ?? question.Answers,
				request.CorrectAnswer,
				request.Explanation,
				now,
				normalizedMediaMetadata);

			_bankQuestionRepository.Update(question);

			return Result.Success();
		}, cancellationToken);
	}
}
