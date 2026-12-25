using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrganicOption.Infrastructure.Integrations.Background;

namespace OrganicOption.UnitTests;

public class BackgroundQueueTests
{
    private static BackgroundQueue Queue() =>
        new(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<BackgroundQueue>.Instance);

    [Fact]
    public async Task Work_of_one_person_keeps_its_order_and_an_error_stops_nothing()
    {
        using var queue = Queue();
        await queue.StartAsync(CancellationToken.None);
        var person = Guid.NewGuid();
        var seen = new ConcurrentQueue<int>();
        for (var i = 0; i < 20; i++)
        {
            var number = i;
            queue.Add(person, async (_, stop) =>
            {
                await Task.Delay(number % 3, stop);
                seen.Enqueue(number);
                if (number == 5) throw new InvalidOperationException("mail server away");
            });
        }

        await queue.StopAsync(CancellationToken.None); // waits for the work that is left

        Assert.Equal(Enumerable.Range(0, 20), seen);
    }

    [Fact]
    public async Task A_slow_address_holds_up_neither_the_caller_nor_other_people()
    {
        using var queue = Queue();
        await queue.StartAsync(CancellationToken.None);
        var release = new TaskCompletionSource();
        var others = new CountdownEvent(1);
        var slow = new Guid(0, 0, 0, new byte[8]);
        queue.Add(slow, (_, _) => release.Task);
        var other = Enumerable.Range(1, 1000).Select(n => new Guid(n, 0, 0, new byte[8])).First(g => (uint)g.GetHashCode() % 8 != (uint)slow.GetHashCode() % 8);
        queue.Add(other, (_, _) => { others.Signal(); return Task.CompletedTask; });

        Assert.True(others.Wait(TimeSpan.FromSeconds(10)));
        Assert.False(release.Task.IsCompleted);

        release.SetResult();
        await queue.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task After_the_stop_new_work_is_refused_without_an_error()
    {
        using var queue = Queue();
        await queue.StartAsync(CancellationToken.None);
        await queue.StopAsync(CancellationToken.None);
        var ran = false;
        queue.Add(Guid.NewGuid(), (_, _) => { ran = true; return Task.CompletedTask; });
        await Task.Delay(50);
        Assert.False(ran);
    }
}
