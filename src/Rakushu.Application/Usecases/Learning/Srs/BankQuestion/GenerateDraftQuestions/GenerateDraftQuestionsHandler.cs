using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using Rakushu.Application.Abstractions.Infrastructure.AiService;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using BankQuestionEntity = Rakushu.Domain.Entities.Srs.BankQuestion.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.GenerateDraftQuestions;

internal sealed class GenerateDraftQuestionsHandler : IRequestHandler<GenerateDraftQuestionsCommand, Result<int>>
{
	private static readonly string[] FallbackDistractorMeanings =
	[
		"Điểm thắc mắc, nghi vấn",
		"Nội dung được thảo luận",
		"Vấn đề cần giải quyết",
		"Lịch trình, kế hoạch dự kiến",
		"Phương pháp thực hiện",
		"Kết quả kiểm tra, đánh giá",
		"Tùy trường hợp, có khi ...",
		"Nếu có điều gì xảy ra",
		"Nội dung được ghi chép",
		"Khi ..., vào dịp ..."
	];

	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly IQuizContentGenerator _quizContentGenerator;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ILogger<GenerateDraftQuestionsHandler> _logger;

	public GenerateDraftQuestionsHandler(
		IBankQuestionRepository bankQuestionRepository,
		ILearningUnitRepository learningUnitRepository,
		IQuizContentGenerator quizContentGenerator,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		ILogger<GenerateDraftQuestionsHandler> logger)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_learningUnitRepository = learningUnitRepository;
		_quizContentGenerator = quizContentGenerator;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_logger = logger;
	}

	public async Task<Result<int>> Handle(
		GenerateDraftQuestionsCommand request,
		CancellationToken cancellationToken)
	{
		int batchSize = Math.Clamp(request.BatchSize, 1, 50);

		var meanings = await _bankQuestionRepository.GetMeaningsNeedingDraftQuestionsAsync(
			batchSize,
			cancellationToken);

		if (meanings.Count == 0)
		{
			return Result.Success(0);
		}

		var questionTypeId = await _bankQuestionRepository.GetQuestionTypeIdByCodeAsync("WORD_TO_MEANING", cancellationToken)
			?? await _bankQuestionRepository.GetDefaultQuestionTypeIdAsync(cancellationToken);

		var meaningGuids = meanings.Select(m => m.Id.Value).ToList();
		var mediaContexts = await _learningUnitRepository.GetMediaContextByMeaningIdsAsync(meaningGuids, cancellationToken);

		var prompts = meanings.Select(m =>
		{
			mediaContexts.TryGetValue(m.Id.Value, out var mc);
			var sentence = mc?.OriginalSentence ?? m.KnowledgeUnit?.Expression ?? m.Meaning;
			return new GenerateQuizContentPrompt(
				m.Id.Value,
				m.KnowledgeUnit?.Expression ?? string.Empty,
				m.KnowledgeUnit?.Reading,
				m.Meaning,
				sentence);
		}).ToList();

		IReadOnlyDictionary<Guid, GeneratedQuizPromptAndExplanation> llmResults;
		try
		{
			llmResults = await _quizContentGenerator.GenerateQuizContentBatchAsync(prompts, cancellationToken);
		}
		catch (Exception ex)
		{
			_logger.LogWarning(ex, "Failed to call AI quiz content generator, falling back to templates.");
			llmResults = new Dictionary<Guid, GeneratedQuizPromptAndExplanation>();
		}

		var excludeIds = meanings.Select(m => m.Id);
		var distractorPool = await _bankQuestionRepository.GetRandomDistractorMeaningsAsync(
			excludeIds,
			Math.Max(meanings.Count * 3, 12),
			cancellationToken);

		var now = _systemClock.UtcNow;
		int generatedCount = 0;

		return await _unitOfWork.ExecuteAsync(async () =>
		{
			foreach (var meaning in meanings)
			{
				if (cancellationToken.IsCancellationRequested)
				{
					break;
				}

				// Double check if question was added concurrently
				bool alreadyExists = await _bankQuestionRepository.HasDraftOrPublishedQuestionAsync(meaning.Id, cancellationToken);
				if (alreadyExists)
				{
					continue;
				}

				var itemDistractors = PickDistractors(meaning.Meaning, distractorPool);

				var options = new List<(string Text, bool IsCorrect)>
				{
					(meaning.Meaning, true),
					(itemDistractors[0], false),
					(itemDistractors[1], false),
					(itemDistractors[2], false)
				};

				var shuffled = options.OrderBy(_ => Random.Shared.Next()).ToList();
				var labels = new[] { "A", "B", "C", "D" };
				string correctChoiceId = "A";
				var choiceList = new List<object>();

				for (int i = 0; i < shuffled.Count; i++)
				{
					var label = labels[i];
					if (shuffled[i].IsCorrect)
					{
						correctChoiceId = label;
					}
					choiceList.Add(new { id = label, text = shuffled[i].Text });
				}

				var choicesJson = JsonSerializer.Serialize(choiceList);

				var expression = meaning.KnowledgeUnit?.Expression ?? string.Empty;
				var reading = meaning.KnowledgeUnit?.Reading;

				string promptText;
				string? explanationText;

				if (llmResults.TryGetValue(meaning.Id.Value, out var gen)
					&& !string.IsNullOrWhiteSpace(gen.Prompt))
				{
					promptText = gen.Prompt;
					explanationText = gen.Explanation;
				}
				else
				{
					promptText = $"Từ/ngữ pháp 「{expression}」 có ý nghĩa là gì?";
					explanationText = $"「{expression}」{(string.IsNullOrWhiteSpace(reading) ? "" : $"({reading})")} có nghĩa là: {meaning.Meaning}.";
				}

				var draftResult = BankQuestionEntity.CreateDraftFromAi(
					meaning.Id,
					questionTypeId,
					promptText,
					choicesJson,
					correctChoiceId,
					now,
					explanationText,
					mediaMetadata: null);

				if (draftResult.IsSuccess)
				{
					_bankQuestionRepository.Add(draftResult.Value);
					generatedCount++;
				}
				else
				{
					_logger.LogWarning("Failed to create draft question for meaning {MeaningId}: {Error}",
						meaning.Id.Value, draftResult.Error);
				}
			}

			return Result.Success(generatedCount);
		}, cancellationToken);
	}

	private static List<string> PickDistractors(string targetMeaning, IReadOnlyList<string> dbPool)
	{
		var picked = new List<string>(3);
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		if (!string.IsNullOrWhiteSpace(targetMeaning))
		{
			seen.Add(targetMeaning.Trim());
		}

		if (dbPool.Count > 0)
		{
			var candidates = dbPool
				.Where(d => !string.IsNullOrWhiteSpace(d))
				.Select(d => d.Trim())
				.Where(seen.Add)
				.OrderBy(_ => Random.Shared.Next())
				.Take(3);

			picked.AddRange(candidates);
		}

		if (picked.Count < 3)
		{
			foreach (var fallback in FallbackDistractorMeanings)
			{
				if (picked.Count >= 3)
				{
					break;
				}

				if (seen.Add(fallback))
				{
					picked.Add(fallback);
				}
			}
		}

		return picked;
	}
}
