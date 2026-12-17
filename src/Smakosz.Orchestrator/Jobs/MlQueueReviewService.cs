using Hangfire;
using Microsoft.EntityFrameworkCore;
using Smakosz.Application.Common.Interfaces;
using Smakosz.Domain.Enums;

namespace Smakosz.Orchestrator.Jobs;

public class MlQueueReviewService(ISmakoszDbContext db, ILogger<MlQueueReviewService> logger)
{
    [DisableConcurrentExecution(60)]
    public Task ApplyDemoModeAsync(CancellationToken ct) => ReturnToManualAsync(includeTraining: true, ct);

    public async Task ReturnToManualAsync(bool includeTraining, CancellationToken ct)
    {
        string[] jobTypes = includeTraining
            ? ["ncf_training", "text_moderation", "image_moderation", "text_moderation_batch", "image_moderation_batch"]
            : ["text_moderation_batch", "image_moderation_batch"];
        var jobStatuses = new[] { JobStatus.Pending, JobStatus.Processing };

        var jobs = await db.SystemJobs
            .Where(j => jobTypes.Contains(j.Type) && jobStatuses.Contains(j.Status))
            .ToListAsync(ct);

        foreach (var job in jobs)
            job.Status = JobStatus.Cancelled;

        var reviews = await db.Reviews
            .Where(r => r.ModerationStatus == ContentModerationStatus.Processing)
            .ToListAsync(ct);
        foreach (var r in reviews)
            r.ModerationStatus = ContentModerationStatus.Pending;

        var edits = await db.RestaurantEditRequests
            .Where(e => e.ModerationStatus == ContentModerationStatus.Processing)
            .ToListAsync(ct);
        foreach (var e in edits)
            e.ModerationStatus = ContentModerationStatus.Pending;

        var dishes = await db.Dishes
            .Where(d => d.ModerationStatus == ContentModerationStatus.Processing)
            .ToListAsync(ct);
        foreach (var d in dishes)
            d.ModerationStatus = ContentModerationStatus.Pending;

        var restaurants = await db.Restaurants
            .Where(r => r.ModerationStatus == ContentModerationStatus.Processing)
            .ToListAsync(ct);
        foreach (var r in restaurants)
            r.ModerationStatus = ContentModerationStatus.Pending;

        var sections = await db.MenuSections
            .Where(ms => ms.ModerationStatus == ContentModerationStatus.Processing)
            .ToListAsync(ct);
        foreach (var ms in sections)
            ms.ModerationStatus = ContentModerationStatus.Pending;

        var assets = await db.MediaAssets
            .Where(a => a.ModerationStatus == ContentModerationStatus.Processing)
            .ToListAsync(ct);
        foreach (var a in assets)
            a.ModerationStatus = ContentModerationStatus.Pending;

        var contentCount = reviews.Count + edits.Count + dishes.Count + restaurants.Count + sections.Count + assets.Count;

        if (jobs.Count > 0 || contentCount > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation(
                "Cancelled {JobCount} model jobs and returned {ContentCount} items to manual moderation",
                jobs.Count, contentCount);
        }
    }
}
