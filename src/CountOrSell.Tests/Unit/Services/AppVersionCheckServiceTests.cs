using CountOrSell.Api.Background.AppVersion;
using CountOrSell.Data.Repositories;
using CountOrSell.Domain.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace CountOrSell.Tests.Unit.Services;

// The background check must notify admins only of a newer release. It used string
// inequality, so an instance ahead of a lagging or stale releases/latest was told an
// older version was "available" while the About and Updates views said otherwise.
public class AppVersionCheckServiceTests
{
    private readonly Mock<IAppVersionService> _versionService = new();
    private readonly Mock<IUpdateRepository> _updateRepo = new();
    private readonly Mock<IAdminNotificationService> _notifications = new();

    private AppVersionCheckService CreateService()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_versionService.Object);
        services.AddSingleton(_updateRepo.Object);
        services.AddSingleton(_notifications.Object);
        var provider = services.BuildServiceProvider();
        return new AppVersionCheckService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AppVersionCheckService>.Instance);
    }

    private void Arrange(string? latest, string? stored)
    {
        _versionService.Setup(s => s.FetchLatestVersionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(latest);
        _updateRepo.Setup(r => r.GetLatestApplicationVersionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(stored);
    }

    private void VerifyNotified(Times times) =>
        _notifications.Verify(
            n => n.NotifyAsync(It.IsAny<string>(), "update", It.IsAny<CancellationToken>()),
            times);

    [Fact]
    public async Task Notifies_When_A_Newer_Release_Is_Found()
    {
        Arrange(latest: "1.3.0", stored: "1.2.1");

        await CreateService().RunVersionCheckAsync("1.2.1", CancellationToken.None);

        VerifyNotified(Times.Once());
        _updateRepo.Verify(r => r.SetLatestApplicationVersionAsync("1.3.0", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    // The reported case: the instance runs 1.2.1 and the check returns 1.2.0.
    [InlineData("1.2.1", "1.2.0")]
    // String comparison would also misorder digit widths.
    [InlineData("1.10.0", "1.9.0")]
    public async Task Does_Not_Notify_When_The_Release_Is_Older(string current, string latest)
    {
        Arrange(latest: latest, stored: "something-else");

        await CreateService().RunVersionCheckAsync(current, CancellationToken.None);

        VerifyNotified(Times.Never());
        // The observed latest is still recorded; only the notification is suppressed.
        _updateRepo.Verify(r => r.SetLatestApplicationVersionAsync(latest, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Does_Not_Notify_When_The_Release_Matches_The_Instance()
    {
        Arrange(latest: "1.2.1", stored: "1.2.0");

        await CreateService().RunVersionCheckAsync("1.2.1", CancellationToken.None);

        VerifyNotified(Times.Never());
    }

    [Fact]
    public async Task Does_Not_Notify_When_The_Release_Is_Unparseable()
    {
        Arrange(latest: "not-a-version", stored: "1.2.0");

        await CreateService().RunVersionCheckAsync("1.2.1", CancellationToken.None);

        VerifyNotified(Times.Never());
    }

    [Fact]
    public async Task Does_Not_Notify_Again_When_The_Latest_Is_Unchanged()
    {
        Arrange(latest: "1.3.0", stored: "1.3.0");

        await CreateService().RunVersionCheckAsync("1.2.1", CancellationToken.None);

        VerifyNotified(Times.Never());
        _updateRepo.Verify(r => r.SetLatestApplicationVersionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
