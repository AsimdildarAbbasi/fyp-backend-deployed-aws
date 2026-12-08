using Microsoft.EntityFrameworkCore;
using OBManagementAPI.Models;

namespace OBManagementAPI.Services
{
    public class LeaveReversionService : BackgroundService
    {
        // Kept short so a completed leave is reflected on the floor quickly.
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<LeaveReversionService> _logger;

        public LeaveReversionService(
            IServiceScopeFactory scopeFactory,
            ILogger<LeaveReversionService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async System.Threading.Tasks.Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var processor = scope.ServiceProvider.GetRequiredService<LeaveReversionProcessor>();

                    var processed = await processor.ProcessAsync(stoppingToken);

                    if (processed > 0)
                        _logger.LogInformation("Leave reversion pass handled {Count} assignment(s)", processed);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Failed to process expired leave requests");
                }

                try
                {
                    await System.Threading.Tasks.Task.Delay(Interval, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
