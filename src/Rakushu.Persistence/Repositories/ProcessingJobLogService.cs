using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.JobLog;
using Rakushu.Domain.Entities.Processing.ProcessingJobLog;

namespace Rakushu.Persistence.Repositories;

/// <summary>
/// Each operation uses its own DbContext scope and commits immediately, independent of the
/// caller's business transaction.
/// </summary>
internal sealed class ProcessingJobLogService(
	IServiceScopeFactory scopeFactory,
	ISystemClock clock,
	ILogger<ProcessingJobLogService> logger)
	: IProcessingJobLogService
{
	public async Task<ProcessingJobLogInfo> StartAsync(
		ProcessingJobType jobType,
		ProcessingJobTargetType targetType,
		Guid targetId,
		string serviceName,
		string? input,
		CancellationToken cancellationToken = default,
		Guid? parentJobLogId = null)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		var db = scope.ServiceProvider.GetRequiredService<RakushuDbContext>();

		var stage = ProcessingJobStages.Get(jobType);
		var parentId = parentJobLogId is not null
			? ProcessingJobLogId.From(parentJobLogId.Value)
			: await FindParentAsync(db, stage, targetType, targetId, cancellationToken);

		var log = ProcessingJobLog.Start(
			jobType, targetType, targetId, stage.Sequence, parentId, serviceName, input, clock.UtcNow.UtcDateTime);

		db.ProcessingJobLogs.Add(log);
		await db.SaveChangesAsync(cancellationToken);
		logger.LogInformation(
			"Job {JobType} created (log {JobLogId}, {TargetType} {TargetId}, service {Service}).",
			jobType, log.Id.Value, targetType, targetId, serviceName);
		return ToInfo(log);
	}

	/// <summary>Latest run of any parent job type of the same target (a retry links to the newest run).</summary>
	private static async Task<ProcessingJobLogId?> FindParentAsync(
		RakushuDbContext db,
		ProcessingJobStages.Stage stage,
		ProcessingJobTargetType targetType,
		Guid targetId,
		CancellationToken cancellationToken)
	{
		if (stage.ParentJobTypes.Count == 0)
			return null;

		var parentTypes = stage.ParentJobTypes.ToList();
		var parent = await db.ProcessingJobLogs
			.AsNoTracking()
			.Where(l => l.TargetType == targetType
				&& l.TargetId == targetId
				&& parentTypes.Contains(l.JobType))
			.OrderByDescending(l => l.EndAt ?? l.StartAt)
			.Select(l => l.Id)
			.FirstOrDefaultAsync(cancellationToken);

		return parent;
	}

	public Task SetJobLabelAsync(Guid jobLogId, string jobLabel, CancellationToken cancellationToken = default)
		=> UpdateAsync(jobLogId, log => log.SetJobLabel(jobLabel), "Running", $" (external job {jobLabel})", cancellationToken);

	public Task CompleteAsync(Guid jobLogId, string? output, CancellationToken cancellationToken = default)
		=> UpdateAsync(jobLogId, log => log.Complete(output, clock.UtcNow.UtcDateTime), "Completed", string.Empty, cancellationToken);

	public Task FailAsync(Guid jobLogId, string? output, CancellationToken cancellationToken = default)
		=> UpdateAsync(jobLogId, log => log.Fail(output, clock.UtcNow.UtcDateTime), "Failed", string.Empty, cancellationToken);

	public async Task<ProcessingJobLogInfo?> GetLatestAsync(
		ProcessingJobType jobType,
		Guid targetId,
		CancellationToken cancellationToken = default)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		var db = scope.ServiceProvider.GetRequiredService<RakushuDbContext>();
		var log = await db.ProcessingJobLogs
			.AsNoTracking()
			.Where(l => l.JobType == jobType && l.TargetId == targetId)
			.OrderByDescending(l => l.StartAt)
			.FirstOrDefaultAsync(cancellationToken);
		return log is null ? null : ToInfo(log);
	}

	public async Task<IReadOnlyList<ProcessingJobLogInfo>> GetByTargetsAsync(
		ProcessingJobType jobType,
		IReadOnlyCollection<Guid> targetIds,
		CancellationToken cancellationToken = default)
	{
		if (targetIds.Count == 0)
			return [];

		await using var scope = scopeFactory.CreateAsyncScope();
		var db = scope.ServiceProvider.GetRequiredService<RakushuDbContext>();
		var logs = await db.ProcessingJobLogs
			.AsNoTracking()
			.Where(l => l.JobType == jobType && targetIds.Contains(l.TargetId))
			.OrderByDescending(l => l.StartAt)
			.ToListAsync(cancellationToken);
		return logs.Select(ToInfo).ToList();
	}

	public async Task<IReadOnlyList<ProcessingJobLogDetail>> SearchAsync(
		ProcessingJobLogFilter filter,
		CancellationToken cancellationToken = default)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		var db = scope.ServiceProvider.GetRequiredService<RakushuDbContext>();

		var query = db.ProcessingJobLogs.AsNoTracking();
		if (filter.TargetId is not null)
			query = query.Where(l => l.TargetId == filter.TargetId);
		if (filter.TargetType is not null)
			query = query.Where(l => l.TargetType == filter.TargetType);
		if (filter.JobType is not null)
			query = query.Where(l => l.JobType == filter.JobType);
		if (filter.IsSuccess is not null)
			query = query.Where(l => l.IsSuccess == filter.IsSuccess);
		if (filter.IsFailed is not null)
			query = query.Where(l => l.IsFailed == filter.IsFailed);
		if (filter.ParentJobLogId is not null)
		{
			var parentId = ProcessingJobLogId.From(filter.ParentJobLogId.Value);
			query = query.Where(l => l.ParentJobLogId == parentId);
		}

		return await query
			.OrderBy(l => l.TargetType)
			.ThenBy(l => l.TargetId)
			.ThenBy(l => l.Sequence)
			.ThenBy(l => l.StartAt)
			.Select(l => new ProcessingJobLogDetail(
				l.Id.Value,
				l.Sequence,
				l.ParentJobLogId == null ? null : (Guid?)l.ParentJobLogId.Value,
				l.JobType,
				l.TargetType,
				l.TargetId,
				l.ServiceName,
				l.JobLabel,
				l.Input,
				l.Output,
				l.IsSuccess,
				l.IsFailed,
				l.StartAt,
				l.EndAt))
			.ToListAsync(cancellationToken);
	}

	private async Task UpdateAsync(
		Guid jobLogId,
		Action<ProcessingJobLog> update,
		string status,
		string detail,
		CancellationToken cancellationToken)
	{
		await using var scope = scopeFactory.CreateAsyncScope();
		var db = scope.ServiceProvider.GetRequiredService<RakushuDbContext>();
		var id = ProcessingJobLogId.From(jobLogId);
		var log = await db.ProcessingJobLogs.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
		if (log is null)
			return;

		update(log);
		await db.SaveChangesAsync(cancellationToken);

		var level = status == "Failed" ? LogLevel.Warning : LogLevel.Information;
		logger.Log(level, "Job {JobType} (log {JobLogId}, target {TargetId}) updated: {Status}{Detail}.",
			log.JobType, jobLogId, log.TargetId, status, detail);
	}

	private static ProcessingJobLogInfo ToInfo(ProcessingJobLog log) => new(
		log.Id.Value,
		log.JobType,
		log.TargetId,
		log.Sequence,
		log.JobLabel,
		log.Input,
		log.IsSuccess,
		log.IsFailed,
		log.StartAt,
		log.EndAt);
}
