using CDTN.BLL.Reservations;
using Microsoft.Extensions.Options;

namespace CDTN.API;

public sealed class ReservationExpirationWorkerOptions
{
    public const string Section = "Reservations:ExpirationWorker";
    public bool Enabled { get; set; } = true;
}

public sealed class ReservationExpirationWorker(
    IServiceScopeFactory scopes,
    IOptions<ReservationExpirationWorkerOptions> options,
    IWebHostEnvironment environment,
    ILogger<ReservationExpirationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (environment.IsDevelopment() && !options.Value.Enabled)
        {
            logger.LogInformation("Reservation expiration worker is disabled in Development.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<IReservationExpirationProcessor>();
                var reminded = await processor.ProcessReminderBatchAsync(50, stoppingToken);
                if (reminded > 0) logger.LogInformation("ÄĂ£ gá»­i nháº¯c cho {Count} lÆ°á»£t giá»¯ chá»— sáº¯p háº¿t háº¡n.", reminded);
                var count = await processor.ProcessDueBatchAsync(50, stoppingToken);
                if (count > 0) logger.LogInformation("Đã giải phóng {Count} lượt giữ chỗ hết hạn.", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Lỗi khi xử lý lượt giữ chỗ hết hạn."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
