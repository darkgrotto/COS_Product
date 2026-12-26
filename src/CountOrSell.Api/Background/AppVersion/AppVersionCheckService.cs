using CountOrSell.Data.Repositories;
using CountOrSell.Domain.Services;

namespace CountOrSell.Api.Background.AppVersion;

public class AppVersionCheckService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AppVersionCheckService> _logger;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    public AppVersionCheckService(
        IServiceScopeFactory scopeFactory,
        ILogger<AppVersionCheckService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunVersionCheckAsync(ProductVersion.Current, stoppingToken);
            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    // currentVersion is a parameter rather than read from ProductVersion inside so tests
    // can exercise an instance that is ahead of, level with, or behind the release.
    internal async Task RunVersionCheckAsync(string currentVersion, CancellationToken ct)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var versionService = scope.ServiceProvider.GetRequiredService<IAppVersionService>();
            var updateRepo = scope.ServiceProvider.GetRequiredService<IUpdateRepository>();
            var notificationService = scope.ServiceProvider.GetRequiredService<IAdminNotificationService>();

            var latestVersion = await versionService.FetchLatestVersionAsync(ct);
            if (latestVersion == null) return;

            var stored = await updateRepo.GetLatestApplicationVersionAsync(ct);
            if (stored != latestVersion)
            {
                await updateRepo.SetLatestApplicationVersionAsync(latestVersion, ct);
                // A newer release only. The release check can return an older version
                // (releases/latest lagging, or a stale value after rate limiting), and
                // string inequality would announce that as an available update.
                if (AppVersionComparison.IsUpdateAvailable(currentVersion, latestVersion))
                {
                    await notificationService.NotifyAsync(
                        $"Application version {latestVersion} is available. Current version: {ProductVersion.Display}.",
                        "update", ct);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Application version check failed");
        }
    }
}
