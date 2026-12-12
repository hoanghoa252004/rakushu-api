using System.Text.Json;
using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Usecases.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.CreateBankQuestion;

internal sealed class CreateBankQuestionHandler : IRequestHandler<CreateBankQuestionCommand, Result<Guid>>
{
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly IKnowledgeMeaningRepository _knowledgeMeaningRepository;
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly IKnowledgeUnitActivationService _activationService;

	public CreateBankQuestionHandler(
		IBankQuestionRepository bankQuestionRepository,
		IKnowledgeMeaningRepository knowledgeMeaningRepository,
		ITranscriptRepository transcriptRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		IKnowledgeUnitActivationService activationService)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_knowledgeMeaningRepository = knowledgeMeaningRepository;
		_transcriptRepository = transcriptRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_activationService = activationService;
	}

	public async Task<Result<Guid>> Handle(
		CreateBankQuestionCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var meaningId = KnowledgeMeaningId.From(request.KnowledgeMeaningId);
			var meaning = await _knowledgeMeaningRepository.GetByIdAsync(meaningId, cancellationToken);
			if (meaning is null || !meaning.IsActive)
			{
				return Result.Failure<Guid>(BankQuestionErrors.MeaningNotFound);
			}

			var questionType = await _bankQuestionRepository.GetQuestionTypeByIdAsync(request.QuestionTypeId, cancellationToken);
			if (questionType is null)
			{
				return Result.Failure<Guid>(BankQuestionErrors.QuestionTypeNotFound);
			}

			if (!questionType.IsActive)
			{
				return Result.Failure<Guid>(BankQuestionErrors.QuestionTypeInactive);
			}

			string? normalizedMediaMetadata = null;
			if (QuestionMediaHelper.IsMediaQuestionType(questionType.Code))
			{
				if (!request.SegmentId.HasValue || request.SegmentId.Value == Guid.Empty)
				{
					return Result.Failure<Guid>(BankQuestionErrors.MediaSegmentRequired);
				}

				var segmentExists = await _transcriptRepository.SegmentExistsInPublishedCuratedVideoAsync(
					TranscriptSegmentId.From(request.SegmentId.Value),
					cancellationToken);

				if (!segmentExists)
				{
					return Result.Failure<Guid>(BankQuestionErrors.MediaSegmentNotFound);
				}

				normalizedMediaMetadata = QuestionMediaHelper.BuildMinimalMediaMetadataJson(request.SegmentId);
			}

			string answersJson = "[]";
			if (questionType.AnswerMode == QuestionAnswerMode.MultipleChoice)
			{
				if (request.Answers is null || request.Answers.Count < 2)
				{
					return Result.Failure<Guid>(BankQuestionErrors.ChoicesRequiredForMultipleChoice);
				}

				bool correctAnswerExists = request.Answers.Any(c =>
					string.Equals(c.Id.Trim(), request.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase) ||
					string.Equals(c.Text.Trim(), request.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase));

				if (!correctAnswerExists)
				{
					return Result.Failure<Guid>(BankQuestionErrors.ChoiceNotFound);
				}

				bool duplicateChoiceIds = request.Answers
					.GroupBy(c => c.Id.Trim(), StringComparer.OrdinalIgnoreCase)
					.Any(g => g.Count() > 1);

				if (duplicateChoiceIds)
				{
					return Result.Failure<Guid>(BankQuestionErrors.DuplicateChoiceId);
				}

				bool duplicateChoiceTexts = request.Answers
					.GroupBy(c => c.Text.Trim(), StringComparer.OrdinalIgnoreCase)
					.Any(g => g.Count() > 1);

				if (duplicateChoiceTexts)
				{
					return Result.Failure<Guid>(BankQuestionErrors.DuplicateChoiceText);
				}

				var answersPayload = request.Answers.Select(c => new
				{
					id = c.Id.Trim(),
					text = c.Text.Trim()
				});

				answersJson = JsonSerializer.Serialize(answersPayload);
			}

			bool hadUsableBefore = await _activationService.HasUsableQuestionAsync(meaningId, cancellationToken);

			var existing = await _bankQuestionRepository.FindDuplicateAsync(
				meaningId,
				request.QuestionTypeId,
				request.Question,
				cancellationToken);

			if (existing is not null)
			{
				if (existing.IsActive)
				{
					return Result.Failure<Guid>(BankQuestionErrors.DuplicateQuestion);
				}

				// If previously soft-deleted, reactivate and refresh with latest answers and details
				var reactivateNow = _systemClock.UtcNow;

				existing.Reactivate(
					answersJson,
					request.CorrectAnswer,
					request.Explanation,
					reactivateNow,
					normalizedMediaMetadata,
					request.IsActive);

				if (!hadUsableBefore
					&& existing.Status == QuestionStatus.Published
					&& existing.IsActive
					&& meaning.KnowledgeUnit is not null)
				{
					await _activationService.TryAutoActivateForMeaningAsync(
						meaning.KnowledgeUnit,
						meaningId,
						reactivateNow,
						cancellationToken);
				}

				return Result.Success(existing.Id.Value);
			}

			var now = _systemClock.UtcNow;

			var createResult = Domain.Entities.Srs.BankQuestion.BankQuestion.Create(
				meaningId,
				QuestionTypeId.From(request.QuestionTypeId),
				request.Question,
				answersJson,
				request.CorrectAnswer,
				now,
				request.Explanation,
				request.IsActive,
				normalizedMediaMetadata);

			if (createResult.IsFailure)
			{
				return Result.Failure<Guid>(createResult.Error);
			}

			var bankQuestion = createResult.Value;
			_bankQuestionRepository.Add(bankQuestion);

			if (!hadUsableBefore
				&& bankQuestion.Status == QuestionStatus.Published
				&& bankQuestion.IsActive
				&& meaning.KnowledgeUnit is not null)
			{
				await _activationService.TryAutoActivateForMeaningAsync(
					meaning.KnowledgeUnit,
					meaningId,
					now,
					cancellationToken);
			}

			return Result.Success(bankQuestion.Id.Value);
		}, cancellationToken);
	}
}
