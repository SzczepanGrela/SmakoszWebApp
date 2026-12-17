using Hangfire.Server;
using Smakosz.Application.Common.Interfaces;

namespace Smakosz.Orchestrator.Jobs;

public sealed class DisabledMlJobFilter : IServerFilter
{
    private static readonly HashSet<Type> MlJobTypes =
    [
        typeof(NcfTrainingService),
        typeof(INcfTrainingService),
        typeof(NcfModelActivationService),
        typeof(INcfModelStorageService),
        typeof(ModerationBatchAggregatorService),
        typeof(IModerationAggregationService),
        typeof(HeartbeatMonitorService),
        typeof(ModerationAggregationSchedulerService),
    ];

    public void OnPerforming(PerformingContext context)
    {
        if (MlJobTypes.Contains(context.BackgroundJob.Job.Type))
            context.Canceled = true;
    }

    public void OnPerformed(PerformedContext context) { }
}
