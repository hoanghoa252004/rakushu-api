using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Rakushu.Application.Abstractions.Persistence.Queries;
using Rakushu.Application.Usecases.Embedding;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Entities.Configuration.SystemConfiguration;
using Rakushu.Domain.Entities.Curation.IssueCategory;
using Rakushu.Domain.Entities.Curation.Report;
using Rakushu.Domain.Entities.Curation.Report.IssueDetail;
using Rakushu.Domain.Entities.Learning.LearnerEncounteredLearningUnit;
using Rakushu.Domain.Entities.Learning.LearnerEncounterEvent;
using Rakushu.Domain.Entities.Learning.LearnerVideoProgress;
using Rakushu.Domain.Entities.Identity.Role;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Knowledge.ContentCategory;
using Rakushu.Domain.Entities.Knowledge.ContentKnowledgeCollection;
using Rakushu.Domain.Entities.Knowledge.DependencyRelationship;
using Rakushu.Domain.Entities.Knowledge.JapanesePartOfSpeech;
using Rakushu.Domain.Entities.Knowledge.KnowledgeCollection;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Entities.Knowledge.ProficiencyLevel;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Series;
using Rakushu.Domain.Entities.Material.Token;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Video;
using Rakushu.Domain.Entities.Shadowing.ShadowingMaterial;
using Rakushu.Domain.Entities.Shadowing.ShadowingRole;
using Rakushu.Domain.Entities.Shadowing.ShadowingRoleLine;
using Rakushu.Domain.Entities.Shadowing.ShadowingSession;
using Rakushu.Domain.Entities.Shadowing.ShadowingSessionInvitation;
using Rakushu.Domain.Entities.Shadowing.ShadowingSessionMember;
using Rakushu.Domain.Entities.Shadowing.Speaker;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.FlashcardSession;
using Rakushu.Domain.Entities.Srs.QuestionType;
using Rakushu.Domain.Entities.Srs.Quiz;
using Rakushu.Domain.Entities.Srs.QuizAttempt;
using Rakushu.Domain.Entities.Srs.SavedItem;
using Rakushu.Domain.Entities.Subscriptions.Feature;
using Rakushu.Domain.Entities.Subscriptions.Payment;
using Rakushu.Domain.Entities.Subscriptions.Plan;
using Rakushu.Domain.Entities.Subscriptions.Subscription;
using Rakushu.Domain.Entities.Subscriptions.Transaction;
using Rakushu.Persistence.Connection;
using Rakushu.Persistence.Queries;
using Rakushu.Persistence.Repositories;

namespace Rakushu.Persistence.Extensions;

public static class PersistenceServiceCollectionExtensions
{
	public static IServiceCollection AddRakushuPersistence(
		this IServiceCollection services,
		IConfiguration configuration)
	{
		services.AddDbContext<RakushuDbContext>(options =>
		{
			var connectionString = configuration.GetConnectionString("DefaultConnection")
				?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found");

			options.UseNpgsql(connectionString, npgsqlOptions =>
			{
				npgsqlOptions.MigrationsHistoryTable("__EFMigrationsHistory");
				npgsqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(30), null);
				npgsqlOptions.UseVector();
			}).UseSnakeCaseNamingConvention();
		});

		services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<RakushuDbContext>());

		services.AddScoped<ISystemConfigurationRepository, SystemConfigurationRepository>();
		services.AddScoped<CloudBillingSnapshotService>();
		services.AddScoped<Rakushu.Application.Abstractions.Infrastructure.Billing.ICloudBillingService>(sp => sp.GetRequiredService<CloudBillingSnapshotService>());
		services.AddScoped<Rakushu.Application.Abstractions.Infrastructure.Billing.ICloudBillingSnapshotStore>(sp => sp.GetRequiredService<CloudBillingSnapshotService>());
		services.AddScoped<Rakushu.Application.Abstractions.Infrastructure.JobLog.IProcessingJobLogService, ProcessingJobLogService>();
		services.AddScoped<Rakushu.Application.Abstractions.Infrastructure.Configuration.ISystemConfigurationProvider, SystemConfigurationProvider>();
		//services.AddHostedService<Rakushu.Persistence.Configuration.SystemConfigurationSeeder>();
		services.AddScoped<IUserRepository, UserRepository>();
		services.AddScoped<Rakushu.Domain.Entities.Identity.User.PasswordResetCode.IPasswordResetCodeRepository, PasswordResetCodeRepository>();
		services.AddScoped<IRoleRepository, RoleRepository>();
		services.AddScoped<IPlanRepository, PlanRepository>();
		services.AddScoped<IFeatureRepository, FeatureRepository>();
		services.AddScoped<IPaymentRepository, PaymentRepository>();
		services.AddScoped<ITransactionRepository, TransactionRepository>();
		services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
		services.AddScoped<IContentCategoryRepository, ContentCategoryRepository>();
		services.AddScoped<IVideoRepository, VideoRepository>();
		services.AddScoped<Rakushu.Domain.Entities.Assisstant.Conversation.IConversationRepository, ConversationRepository>();
		services.AddScoped<IJapanesePartOfSpeechRepository, JapanesePartOfSpeechRepository>();
		services.AddScoped<IDependencyRelationshipRepository, DependencyRelationshipRepository>();
		services.AddScoped<IProficiencyLevelRepository, ProficiencyLevelRepository>();
		services.AddScoped<ISeriesRepository, SeriesRepository>();
		services.AddScoped<IKnowledgeMeaningRepository, KnowledgeMeaningRepository>();
		//services.AddScoped<IKnowledgeEmbeddingRepository, KnowledgeEmbeddingRepository>();
		services.AddScoped<IKnowledgeCollectionRepository, KnowledgeCollectionRepository>();
		services.AddScoped<ITokenRepository, TokenRepository>();
		services.AddScoped<IKnowledgeUnitRepository, KnowledgeUnitRepository>();
		services.AddScoped<ILearningUnitRepository, LearningUnitRepository>();
		services.AddScoped<IContentKnowledgeCollectionRepository, ContentKnowledgeCollectionRepository>();
		services.AddScoped<ITranscriptRepository, TranscriptRepository>();
		services.AddScoped<ISpeakerRepository, SpeakerRepository>();
		services.AddScoped<IShadowingMaterialRepository, ShadowingMaterialRepository>();
		services.AddScoped<IShadowingRoleRepository, ShadowingRoleRepository>();
		services.AddScoped<IShadowingRoleLineRepository, ShadowingRoleLineRepository>();
		services.AddScoped<IShadowingSessionRepository, ShadowingSessionRepository>();
		services.AddScoped<IShadowingSessionMemberRepository, ShadowingSessionMemberRepository>();
		services.AddScoped<IShadowingSessionInvitationRepository, ShadowingSessionInvitationRepository>();
		services.AddScoped<Rakushu.Domain.Entities.Shadowing.ShadowingAttempt.IShadowingAttemptRepository, ShadowingAttemptRepository>();

		// SRS Repositories
		services.AddScoped<ISavedItemRepository, SavedItemRepository>();
		services.AddScoped<IBankQuestionRepository, BankQuestionRepository>();
		services.AddScoped<IQuestionTypeRepository, QuestionTypeRepository>();
		services.AddScoped<IQuizRepository, QuizRepository>();
		services.AddScoped<IQuizAttemptRepository, QuizAttemptRepository>();
		services.AddScoped<IFlashcardSessionRepository, FlashcardSessionRepository>();

		// Curation Repositories
		services.AddScoped<IIssueCategoryRepository, IssueCategoryRepository>();
		services.AddScoped<IReportRepository, ReportRepository>();
		services.AddScoped<IIssueDetailRepository, IssueDetailRepository>();

		// Video History & Encounter Tracking Repositories
		services.AddScoped<ILearnerVideoProgressRepository, LearnerVideoProgressRepository>();
		services.AddScoped<ILearnerEncounteredLearningUnitRepository, LearnerEncounteredLearningUnitRepository>();
		services.AddScoped<ILearnerEncounterEventRepository, LearnerEncounterEventRepository>();

		// Read-Only Analytics Query Services
		services.AddScoped<ILearnerAnalyticsQueryService, LearnerAnalyticsQueryService>();
		services.AddScoped<ICuratorAnalyticsQueryService, CuratorAnalyticsQueryService>();
		services.AddScoped<IFinanceAnalyticsQueryService, FinanceAnalyticsQueryService>();
		services.AddScoped<IAdminAnalyticsQueryService, AdminAnalyticsQueryService>();
		services.AddScoped<IVideoRecommendationQueryService, VideoRecommendationQueryService>();

		DefaultTypeMap.MatchNamesWithUnderscores = true;
		services.AddScoped<IDbConnectionFactory, NpgsqlConnectionFactory>();
		return services;
	}
}
