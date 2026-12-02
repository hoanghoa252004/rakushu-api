using Rakushu.Domain.Entities.Srs.QuestionType;
using SavedItemEntity = Rakushu.Domain.Entities.Srs.SavedItem.SavedItem;
using BankQuestionEntity = Rakushu.Domain.Entities.Srs.BankQuestion.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.QuizAttempt.CreateQuizAttempt;

internal static class SrsQuestionSelector
{
	public static BankQuestionEntity PickQuestionForSrsStage(
		SavedItemEntity item,
		IReadOnlyList<BankQuestionEntity> matchingQuestions)
	{
		if (matchingQuestions.Count == 0)
			throw new InvalidOperationException("matchingQuestions cannot be empty.");

		if (matchingQuestions.Count == 1)
			return matchingQuestions[0];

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

		// 1. Try finding questions matching primary SRS stage
		var primaryMatches = matchingQuestions
			.Where(q => q.QuestionType?.SrsStage == primaryStage)
			.ToList();

		if (primaryMatches.Count > 0)
			return primaryMatches[Random.Shared.Next(primaryMatches.Count)];

		// 2. Fallback to secondary SRS stage
		var secondaryMatches = matchingQuestions
			.Where(q => q.QuestionType?.SrsStage == secondaryStage)
			.ToList();

		if (secondaryMatches.Count > 0)
			return secondaryMatches[Random.Shared.Next(secondaryMatches.Count)];

		// 3. Fallback to any available question
		return matchingQuestions[Random.Shared.Next(matchingQuestions.Count)];
	}
}
