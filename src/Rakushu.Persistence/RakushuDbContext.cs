using MediatR;
using Microsoft.EntityFrameworkCore;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Events.DomainEvent;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.Role;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Identity.User.EmailVerificationToken;
using Rakushu.Domain.Entities.Identity.User.PasswordResetCode;
using Rakushu.Domain.Entities.Identity.User.Profile;
using Rakushu.Domain.Entities.Identity.User.Profile.Interest;
using Rakushu.Domain.Entities.Identity.User.RefreshToken;
using Rakushu.Domain.Entities.Knowledge.ContentCategory;
using Rakushu.Domain.Entities.Knowledge.ContentKnowledgeCollection;
using Rakushu.Domain.Entities.Knowledge.DependencyRelationship;
using Rakushu.Domain.Entities.Knowledge.JapanesePartOfSpeech;
using Rakushu.Domain.Entities.Knowledge.KnowledgeCollection;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnitElement;
using Rakushu.Domain.Entities.Knowledge.ProficiencyLevel;
using Rakushu.Domain.Entities.Material.Bunsetsu;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Series;
using Rakushu.Domain.Entities.Material.Subtitle;
using Rakushu.Domain.Entities.Material.Token;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptItem;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSpeaker;
using Rakushu.Domain.Entities.Material.Video;
using Rakushu.Domain.Entities.Material.Video.MediaAsset;
using Rakushu.Domain.Entities.Shadowing.ShadowingAssessment;
using Rakushu.Domain.Entities.Shadowing.ShadowingAssessment.ShadowingAssessmentDetail;
using Rakushu.Domain.Entities.Shadowing.ShadowingAttempt;
using Rakushu.Domain.Entities.Shadowing.ShadowingAttempt.ShadowingAttemptDetail;
using Rakushu.Domain.Entities.Shadowing.ShadowingMaterial;
using Rakushu.Domain.Entities.Shadowing.ShadowingRole;
using Rakushu.Domain.Entities.Shadowing.ShadowingRoleLine;
using Rakushu.Domain.Entities.Shadowing.ShadowingSession;
using Rakushu.Domain.Entities.Shadowing.ShadowingSessionInvitation;
using Rakushu.Domain.Entities.Shadowing.ShadowingSessionMember;
using Rakushu.Domain.Entities.Shadowing.Speaker;
using Rakushu.Domain.Entities.Subscriptions.Entitlement;
using Rakushu.Domain.Entities.Subscriptions.Feature;
using Rakushu.Domain.Entities.Subscriptions.Payment;
using Rakushu.Domain.Entities.Subscriptions.Plan;
using Rakushu.Domain.Entities.Subscriptions.Subscription;
using Rakushu.Domain.Entities.Subscriptions.Subscription.SubscriptionUsage;
using Rakushu.Domain.Entities.Subscriptions.Transaction;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;
using Rakushu.Domain.Entities.Srs.Quiz;
using Rakushu.Domain.Entities.Srs.Quiz.Question;
using Rakushu.Domain.Entities.Srs.QuizAttempt;
using Rakushu.Domain.Entities.Srs.QuizAttempt.QuizAttemptItem;
using Rakushu.Domain.Entities.Srs.FlashcardSession;
using Rakushu.Domain.Entities.Srs.FlashcardSession.FlashcardSessionItem;
using Rakushu.Domain.Entities.Srs.SavedItem;
using Rakushu.Domain.Entities.Srs.SavedItem.SrsImmersionBoostLog;
using Rakushu.Domain.Entities.Srs.SavedItem.SrsScheduleDetail;
using Rakushu.Domain.Entities.Srs.SavedItem.SrsSchedule;
using Rakushu.Domain.Entities.Curation.IssueCategory;
using Rakushu.Domain.Entities.Curation.Report;
using Rakushu.Domain.Entities.Curation.Report.IssueDetail;
using Rakushu.Domain.Entities.Learning.LearnerEncounteredLearningUnit;
using Rakushu.Domain.Entities.Learning.LearnerEncounterEvent;
using Rakushu.Domain.Entities.Learning.LearnerVideoProgress;
using Rakushu.Persistence.Configurations.Knowledge;

namespace Rakushu.Persistence;

public class RakushuDbContext : DbContext, IUnitOfWork
{
	private readonly IPublisher _publisher;
	public RakushuDbContext( 
		DbContextOptions<RakushuDbContext> options, 
		IPublisher publisher) : base(options)
	{
		_publisher = publisher;
	}

	// Identity
	public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();
	public DbSet<Interest> Interests => Set<Interest>();
	public DbSet<PasswordResetCode> PasswordResetCodes => Set<PasswordResetCode>();
	public DbSet<Profile> Profiles => Set<Profile>();
	public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
	public DbSet<Role> Roles => Set<Role>();
	public DbSet<User> Users => Set<User>();



	// Knowledge
	public DbSet<ContentCategory> ContentCategories => Set<ContentCategory>();
	public DbSet<ContentKnowledgeCollection> ContentKnowledgeCollections => Set<ContentKnowledgeCollection>();
	public DbSet<KnowledgeCollection> KnowledgeCollections => Set<KnowledgeCollection>();
	public DbSet<KnowledgeMeaning> KnowledgeMeanings => Set<KnowledgeMeaning>();
	public DbSet<KnowledgeUnit> KnowledgeUnits => Set<KnowledgeUnit>();
	public DbSet<DependencyRelationship> DependencyRelationships => Set<DependencyRelationship>();
	public DbSet<JapanesePartOfSpeech> JapanesePartOfSpeeches => Set<JapanesePartOfSpeech>();
	public DbSet<ProficiencyLevel> ProficiencyLevels => Set<ProficiencyLevel>();
	//public DbSet<KnowledgeEmbedding> KnowledgeEmbeddings => Set<KnowledgeEmbedding>();
	public DbSet<KnowledgeUnitElement> KnowledgeUnitElements => Set<KnowledgeUnitElement>();


	// Material
	public DbSet<Bunsetsu> Bunsetsu => Set<Bunsetsu>();
	public DbSet<LearningUnit> LearningUnits => Set<LearningUnit>();
	public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
	public DbSet<Series> Series => Set<Series>();
	public DbSet<Subtitle> Subtitles => Set<Subtitle>();
	public DbSet<Token> Tokens => Set<Token>();
	public DbSet<Transcript> Transcripts => Set<Transcript>();
	public DbSet<TranscriptItem> TranscriptItems => Set<TranscriptItem>();
	public DbSet<TranscriptSegment> TranscriptSegments => Set<TranscriptSegment>();
	public DbSet<TranscriptSpeaker> TranscriptSpeakers => Set<TranscriptSpeaker>();
	public DbSet<Video> Videos => Set<Video>();

	// Configuration
	public DbSet<Rakushu.Domain.Entities.Configuration.SystemConfiguration.SystemConfiguration> SystemConfigurations => Set<Rakushu.Domain.Entities.Configuration.SystemConfiguration.SystemConfiguration>();
	public DbSet<Rakushu.Domain.Entities.Configuration.SystemConfigurationHistory.SystemConfigurationHistory> SystemConfigurationHistories => Set<Rakushu.Domain.Entities.Configuration.SystemConfigurationHistory.SystemConfigurationHistory>();

	// Processing
	public DbSet<Rakushu.Domain.Entities.Processing.ProcessingJobLog.ProcessingJobLog> ProcessingJobLogs => Set<Rakushu.Domain.Entities.Processing.ProcessingJobLog.ProcessingJobLog>();

	// Analytics
	public DbSet<Rakushu.Domain.Entities.Analytics.CloudBilling.CloudCostRecord> CloudCostRecords => Set<Rakushu.Domain.Entities.Analytics.CloudBilling.CloudCostRecord>();
	public DbSet<Rakushu.Domain.Entities.Analytics.CloudBilling.CloudUsageRecord> CloudUsageRecords => Set<Rakushu.Domain.Entities.Analytics.CloudBilling.CloudUsageRecord>();

	// Subscriptions
	public DbSet<Entitlement> Entitlements => Set<Entitlement>();
	public DbSet<Feature> Features => Set<Feature>();
	public DbSet<Payment> Payments => Set<Payment>();
	public DbSet<Plan> Plans => Set<Plan>();
	public DbSet<Subscription> Subscriptions => Set<Subscription>();
	public DbSet<SubscriptionUsage> SubscriptionUsages => Set<SubscriptionUsage>();
	public DbSet<Transaction> Transactions => Set<Transaction>();

	// Shadowing
	public DbSet<Speaker> Speakers => Set<Speaker>();
	public DbSet<ShadowingAssessment> ShadowingAssessments => Set<ShadowingAssessment>();
	public DbSet<ShadowingAssessmentDetail> ShadowingAssessmentDetails => Set<ShadowingAssessmentDetail>();
	public DbSet<ShadowingAttempt> ShadowingAttempts => Set<ShadowingAttempt>();
	public DbSet<ShadowingAttemptDetail> ShadowingAttemptDetails => Set<ShadowingAttemptDetail>();
	public DbSet<ShadowingMaterial> ShadowingMaterials => Set<ShadowingMaterial>();
	public DbSet<ShadowingRole> ShadowingRoles => Set<ShadowingRole>();
	public DbSet<ShadowingRoleLine> ShadowingRoleLines => Set<ShadowingRoleLine>();
	public DbSet<ShadowingSession> ShadowingSessions => Set<ShadowingSession>();
	public DbSet<ShadowingSessionInvitation> ShadowingSessionInvitations => Set<ShadowingSessionInvitation>();
	public DbSet<ShadowingSessionMember> ShadowingSessionMembers => Set<ShadowingSessionMember>();

	// SRS & Question Bank
	public DbSet<QuestionType> QuestionTypes => Set<QuestionType>();
	public DbSet<BankQuestion> BankQuestions => Set<BankQuestion>();
	public DbSet<SavedItem> SavedItems => Set<SavedItem>();
	public DbSet<SrsSchedule> SrsSchedules => Set<SrsSchedule>();
	public DbSet<SrsScheduleDetail> SrsScheduleDetails => Set<SrsScheduleDetail>();
	public DbSet<SrsImmersionBoostLog> SrsImmersionBoostLogs => Set<SrsImmersionBoostLog>();
	public DbSet<Quiz> Quizzes => Set<Quiz>();
	public DbSet<Question> Questions => Set<Question>();
	public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
	public DbSet<QuizAttemptItem> QuizAttemptItems => Set<QuizAttemptItem>();
	public DbSet<FlashcardSession> FlashcardSessions => Set<FlashcardSession>();
	public DbSet<FlashcardSessionItem> FlashcardSessionItems => Set<FlashcardSessionItem>();

	// Assistant
	public DbSet<Rakushu.Domain.Entities.Assisstant.Conversation.Conversation> Conversations => Set<Rakushu.Domain.Entities.Assisstant.Conversation.Conversation>();
	public DbSet<Rakushu.Domain.Entities.Assisstant.Message.Message> Messages => Set<Rakushu.Domain.Entities.Assisstant.Message.Message>();
	public DbSet<Rakushu.Domain.Entities.Assisstant.Attachment.Attachment> Attachments => Set<Rakushu.Domain.Entities.Assisstant.Attachment.Attachment>();
	public DbSet<Rakushu.Domain.Entities.Assisstant.Message.MessageEmbedding.MessageEmbedding> MessageEmbeddings => Set<Rakushu.Domain.Entities.Assisstant.Message.MessageEmbedding.MessageEmbedding>();

	// Curation & Issue Reporting
	public DbSet<IssueCategory> IssueCategories => Set<IssueCategory>();
	public DbSet<Report> Reports => Set<Report>();
	public DbSet<IssueDetail> IssueDetails => Set<IssueDetail>();

	// Video History & Learning Unit Encounter Tracking
	public DbSet<LearnerVideoProgress> LearnerVideoProgresses => Set<LearnerVideoProgress>();
	public DbSet<LearnerEncounteredLearningUnit> LearnerEncounteredLearningUnits => Set<LearnerEncounteredLearningUnit>();
	public DbSet<LearnerEncounterEvent> LearnerEncounterEvents => Set<LearnerEncounterEvent>();



	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);
		modelBuilder.ApplyConfigurationsFromAssembly(typeof(RakushuDbContext).Assembly);
	}

	public async Task<T> ExecuteAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
	{
		var strategy = Database.CreateExecutionStrategy();
		return await strategy.ExecuteAsync(async () =>
		{
			await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
			{
				var response = await action();
				if (response is Result result && result.IsFailure)
				{
					await transaction.RollbackAsync(cancellationToken);
					return response;
				}
				do
				{
					var domainEvents = GetDomainEvents();
					if (domainEvents.Any())
					{
						await DispatchDomainEventsAsync(domainEvents, cancellationToken);
					}
				} while (CheckDomainEventRemain());


				await SaveChangesAsync(cancellationToken);
				await transaction.CommitAsync(cancellationToken);

				return response;
			}
		});
	}

	private List<IDomainEvent> GetDomainEvents()
	{
		var domainEventEntities = ChangeTracker.Entries()
			.Select(e => e.Entity)
			.OfType<IHasDomainEvents>()
			.Where(e => e.DomainEvents.Any())
			.ToList();

		var domainEvents = domainEventEntities
			.SelectMany(e => e.DomainEvents)
			.ToList();

		domainEventEntities.ForEach(e => e.ClearDomainEvents());

		return domainEvents;
	}

	private bool CheckDomainEventRemain()
	{
		var domainEventEntities = ChangeTracker.Entries()
			.Select(e => e.Entity)
			.OfType<IHasDomainEvents>()
			.Where(e => e.DomainEvents.Any())
			.ToList();

		var domainEvents = domainEventEntities
			.SelectMany(e => e.DomainEvents)
			.ToList();

		return domainEvents.Any();
	}

	private async Task DispatchDomainEventsAsync(List<IDomainEvent> domainEvents, CancellationToken cancellationToken)
	{
		foreach (var domainEvent in domainEvents)
		{
			await _publisher.Publish(domainEvent, cancellationToken);
		}
	}
}
