using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;
using SavedItemEntity = Rakushu.Domain.Entities.Srs.SavedItem.SavedItem;
using BankQuestionEntity = Rakushu.Domain.Entities.Srs.BankQuestion.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.CreateQuizAttempt;

internal static class SrsQuestionSelector
{
	public static BankQuestionEntity PickQuestionForSrsStage(
		SavedItemEntity item,
		IReadOnlyList<BankQuestionEntity> matchingQuestions,
		Guid? lastBankQuestionId = null,
		Random? random = null)
	{
		if (matchingQuestions.Count == 0)
		{
			throw new InvalidOperationException("matchingQuestions cannot be empty.");
		}

		if (matchingQuestions.Count == 1)
		{
			return matchingQuestions[0];
		}

		var rng = random ?? Random.Shared;

		// Current SRS repetition level from latest schedule review audit log
		int repetitions = item.Schedule?.Details
			.OrderByDescending(d => d.ReviewNumber)
			.Select(d => d.Repetitions)
			.FirstOrDefault() ?? 0;

		QuestionSrsStage primaryStage;
		QuestionSrsStage secondaryStage;

		if (repetitions <= 1)
		{
			// Giai đoạn 1: Mới học (Rep 0 - 1) -> Nhận diện cơ bản (Recognition)
			primaryStage = QuestionSrsStage.Recognition;
			secondaryStage = QuestionSrsStage.Contextual;
		}
		else if (repetitions <= 4)
		{
			// Giai đoạn 2: Đang củng cố (Rep 2 - 4) -> Ngữ cảnh & Cloze (Contextual)
			primaryStage = QuestionSrsStage.Contextual;
			secondaryStage = QuestionSrsStage.Production;
		}
		else
		{
			// Giai đoạn 3: Thành thạo / Master (Rep > 4) -> Active Recall: Gõ phím / Sản xuất (Production)
			primaryStage = QuestionSrsStage.Production;
			secondaryStage = QuestionSrsStage.Contextual;
		}

		// 1. Resolve candidates matching preferred SRS stage
		var primaryMatches = matchingQuestions
			.Where(q => q.QuestionType?.SrsStage == primaryStage)
			.ToList();

		IReadOnlyList<BankQuestionEntity> stageCandidates;
		if (primaryMatches.Count > 0)
		{
			stageCandidates = primaryMatches;
		}
		else
		{
			var secondaryMatches = matchingQuestions
				.Where(q => q.QuestionType?.SrsStage == secondaryStage)
				.ToList();

			stageCandidates = secondaryMatches.Count > 0
				? secondaryMatches
				: matchingQuestions;
		}

		// 2. Avoid repeating the immediately preceding question when alternatives exist
		if (lastBankQuestionId.HasValue && stageCandidates.Count > 1)
		{
			var nonRepeated = stageCandidates
				.Where(q => q.Id.Value != lastBankQuestionId.Value)
				.ToList();

			if (nonRepeated.Count > 0)
			{
				stageCandidates = nonRepeated;
			}
		}

		// 3. Balance selection by video segment so multi-question segments do not dominate
		var buckets = BuildBalancedBuckets(stageCandidates);
		var chosenBucket = buckets[rng.Next(buckets.Count)];
		return chosenBucket[rng.Next(chosenBucket.Count)];
	}

	private static List<List<BankQuestionEntity>> BuildBalancedBuckets(IReadOnlyList<BankQuestionEntity> candidates)
	{
		var buckets = new List<List<BankQuestionEntity>>(candidates.Count);
		var segmentBuckets = new Dictionary<Guid, List<BankQuestionEntity>>();

		foreach (var question in candidates)
		{
			var segmentId = QuestionMediaHelper.ExtractSegmentId(question.MediaMetadata);
			if (segmentId.HasValue)
			{
				if (!segmentBuckets.TryGetValue(segmentId.Value, out var bucket))
				{
					bucket = [];
					segmentBuckets[segmentId.Value] = bucket;
					buckets.Add(bucket);
				}

				bucket.Add(question);
			}
			else
			{
				buckets.Add([question]);
			}
		}

		return buckets;
	}
}
