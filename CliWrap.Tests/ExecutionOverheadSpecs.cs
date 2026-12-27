using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using CliWrap.Buffered;
using CliWrap.Builders;
using CliWrap.EventStream;
using PowerKit.Extensions;

namespace CliWrap.Tests;

public class ExecutionOverheadSpecs
{
    [Test]
    public void I_can_mix_raw_and_escaped_arguments_without_changing_previous_results()
    {
        var builder = new ArgumentsBuilder().Add("raw value", false).Add("");
        var first = builder.Build();
        builder.Add("a\u2003b").Add("tail \\").Add("a\\\"b");
        first.Should().Be("raw value \"\"");
        builder.Build().Should().Be("raw value \"\" \"a\u2003b\" \"tail \\\\\" \"a\\\\\\\"b\"");
    }

    [Test, Timeout(15000)]
    public async Task I_can_reuse_a_command_concurrently_with_independent_cancellation(
        CancellationToken cancellationToken
    )
    {
        var cmd = Cli.Wrap(Dummy.Program.FilePath)
            .WithArguments(["echo", "--separator", "|", "--", "", "é 日", "a\\\"b", "tail \\", ""]);

        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var failed = cmd.ExecuteAsync(canceled.Token);
        var tasks = Enumerable
            .Range(0, 6)
            .Select(_ => cmd.ExecuteBufferedAsync(cancellationToken).Task)
            .ToArray();
        var act = async () => await failed;
        (await act.Should().ThrowAsync<OperationCanceledException>())
            .Which.CancellationToken.Should()
            .Be(canceled.Token);
        Process.IsRunning(failed.ProcessId).Should().BeFalse();
        foreach (var result in await Task.WhenAll(tasks))
        {
            result.StandardOutput.TrimEnd().Should().Be("|é 日|a\\\"b|tail \\|");
            result.StandardError.Should().BeEmpty();
        }
    }

    [Test, Timeout(15000)]
    public async Task My_completed_input_source_still_receives_the_exit_signal(
        CancellationToken cancellationToken
    )
    {
        var exited = false;
        var cmd = Cli.Wrap(Dummy.Program.FilePath)
            .WithStandardInputPipe(
                PipeSource.Create(
                    (_, token) =>
                    {
                        token.Register(() => exited = true);
                        return Task.CompletedTask;
                    }
                )
            );

        await cmd.ExecuteAsync(cancellationToken);
        exited.Should().BeTrue();
    }

    [Test, Timeout(15000)]
    public async Task I_can_drain_both_streams_inherited_by_a_grandchild(
        CancellationToken cancellationToken
    )
    {
        var result = await Cli.Wrap(Dummy.Program.FilePath)
            .WithArguments(["inherit"])
            .ExecuteBufferedAsync(cancellationToken);

        result.StandardOutput.Trim().Should().Be("inherited");
        result.StandardError.Trim().Should().Be("inherited");
    }

    [Test, Timeout(15000)]
    public async Task I_can_cancel_a_slow_consumer_while_both_streams_are_busy(
        CancellationToken cancellationToken
    )
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var cmd = Cli.Wrap(Dummy.Program.FilePath)
            .WithArguments([
                "generate text",
                "--target",
                "both",
                "--lines",
                "100000",
                "--length",
                "10000000",
            ]);
        var pid = 0;
        var count = 0;
        var act = async () =>
        {
            await foreach (var item in cmd.ListenAsync(cts.Token))
            {
                if (item is StartedCommandEvent started)
                    pid = started.ProcessId;
                else if (++count == 16)
                {
                    await Task.Delay(25, cancellationToken);
                    await cts.CancelAsync();
                }
            }
        };

        (await act.Should().ThrowAsync<OperationCanceledException>())
            .Which.CancellationToken.Should()
            .Be(cts.Token);
        count.Should().BeGreaterThanOrEqualTo(16);
        pid.Should().BePositive();
        Process.IsRunning(pid).Should().BeFalse();
    }
}
