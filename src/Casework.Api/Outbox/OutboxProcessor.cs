using System.Text.Json;
using Casework.Application.Abstractions;
using Casework.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Casework.Api.Outbox;

/// <summary>
/// Hosted service that drains the outbox: it polls for messages written inside business
/// transactions and delivers them to the external protocol registry with bounded retries.
/// A message that exceeds the retry budget is left as a dead letter (processed = null,
/// error recorded) for an operator to inspect. This is the same durable-side-effect pattern
/// used with Redis Streams, here on top of SQL Server.
/// </summary>
public sealed class OutboxProcessor(IServiceScopeFactory scopeFactory, ILogger<OutboxProcessor> logger)
    : BackgroundService
{
    private const int MaxAttempts = 5;
    private const int BatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Outbox batch failed");
            }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CaseworkDbContext>();
        var registry = scope.ServiceProvider.GetRequiredService<IExternalProtocolRegistry>();

        var pending = await db.OutboxMessages
            .Where(m => m.ProcessedAt == null && m.Attempts < MaxAttempts)
            .OrderBy(m => m.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (pending.Count == 0)
        {
            return;
        }

        foreach (var message in pending)
        {
            message.RecordAttempt();
            try
            {
                await DispatchAsync(registry, message, ct);
                message.MarkProcessed(DateTimeOffset.UtcNow);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.MarkFailed(ex.Message);
                logger.LogWarning(ex, "Outbox message {Id} failed (attempt {Attempt})", message.Id, message.Attempts);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task DispatchAsync(IExternalProtocolRegistry registry, Domain.Outbox.OutboxMessage message, CancellationToken ct)
    {
        switch (message.Type)
        {
            case "CaseSubmitted":
                var payload = JsonSerializer.Deserialize<CaseSubmittedPayload>(message.Payload)
                    ?? throw new InvalidOperationException("Malformed CaseSubmitted payload.");
                await registry.RegisterAsync(payload.ProtocolNumber, payload.Subject, ct);
                break;
            default:
                throw new InvalidOperationException($"Unknown outbox message type '{message.Type}'.");
        }
    }

    private sealed record CaseSubmittedPayload(Guid Id, string ProtocolNumber, string Subject);
}
