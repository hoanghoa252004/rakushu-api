using Rakushu.Worker.Jobs.Embedding;
using Rakushu.Worker.Jobs.Knowledge.KnowledgeMatching;
using Rakushu.Worker.Jobs.Knowledge.KnowledgeNlp;
using Rakushu.Worker.Jobs.Payment;
using Rakushu.Worker.Jobs.Srs;
using Rakushu.Worker.Jobs.Shadowing;
using Rakushu.Worker.Jobs.Subscription;
using Rakushu.Worker.Jobs.Video.Nlp;
using Rakushu.Worker.Jobs.Video.Review;
using Rakushu.Worker.Jobs.Video.Transcript;
using Rakushu.Worker.Jobs.Video.Transcript.ImportTranscript;
using Rakushu.Worker.Jobs.Video.Transcript.TranslateTranscript;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rakushu.Worker;

internal static class ServiceCollectionExtensions
{
	internal static IServiceCollection AddRakushuWorkerServices(this IServiceCollection services)
	{
		// PAYMENT
		services.AddHostedService<PaymentExpirationWorker>();
		services.AddHostedService<TransactionExpiryWorker>();
		services.AddHostedService<ImportTranscriptWorker>();
		services.AddHostedService<NlpProcessWorker>();
		services.AddHostedService<KnowledgeNlpProcessWorker>();
		services.AddHostedService<KnowledgeMatchingWorker>();
		services.AddHostedService<TranslateTranscriptWorker>();
		services.AddHostedService<VideoReviewingWorker>();
		services.AddHostedService<Rakushu.Worker.Jobs.Video.Import.VideoImportWorker>();
		services.AddHostedService<Rakushu.Worker.Jobs.Video.Moderation.VideoModerationWorker>();
		services.AddHostedService<ShadowingMaterialProcessingWorker>();
		services.AddHostedService<ShadowingSessionExpirationWorker>();
		services.AddHostedService<ShadowingSessionCompletionWorker>();
		services.AddHostedService<ShadowingAudioNormalizationWorker>();
		services.AddHostedService<ShadowingAssessmentWorker>();

		// AUTHENTICATION
		services.AddHostedService<Rakushu.Worker.Jobs.Authentication.PasswordResetCodeExpiryWorker>();

		// SUBSCRIPTION
		services.AddHostedService<SubscriptionTrackingWorker>();

		// SRS LEARNING
		services.AddHostedService<QuizEvaluationWorker>();
		services.AddHostedService<DraftQuestionGenerationWorker>();
		services.AddHostedService<StaleQuizAttemptCleanupWorker>();
		services.AddHostedService<StaleFlashcardSessionCleanupWorker>();

		// ANALYTICS
		services.AddHostedService<Rakushu.Worker.Jobs.Analytics.CloudBillingSyncWorker>();

		return services;
	}
}
