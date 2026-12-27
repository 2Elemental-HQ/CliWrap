using System.Diagnostics;
using CliWrap;
using CliWrap.Builders;

static partial class Probe
{
    static object? sink;
    static readonly string[] Tokens = ["echo", "", "a b", "é日", "a\\\"b", "end space\\"];

    static void Main(string[] args)
    {
        if (args[0] == "child")
            ChildMain(args);
        else if (args[0] == "sample")
            Sample(args[1], args[2], args[3], int.Parse(args[4]));
        else if (args[0] == "profile")
            Profile();
    }

    static void Profile()
    {
        var cmd = Cli.Wrap("dummy");
        var data = new byte[4096 * 256];
        new Random(17).NextBytes(data);
        using var source = new MemoryStream(data);
        using var dest = new MemoryStream(data.Length);
        var target = PipeTarget.ToStream(dest, false);
        using var signal = new CancellationTokenSource();
        var completed = Task.CompletedTask;
        Console.WriteLine("case,n,ns_op,B_op,cpu_ns_op");
        void Measure(string name, Action body, int n = 50000)
        {
            for (int i = 0; i < Math.Min(n, 1000); i++)
                body();
            GC.Collect();
            using var self = Process.GetCurrentProcess();
            var cpu = self.TotalProcessorTime;
            var bytes = GC.GetTotalAllocatedBytes(true);
            var start = Stopwatch.GetTimestamp();
            for (int i = 0; i < n; i++)
                body();
            var elapsed = Stopwatch.GetElapsedTime(start);
            var allocated = GC.GetTotalAllocatedBytes(true) - bytes;
            var used = self.TotalProcessorTime - cpu;
            Console.WriteLine(
                FormattableString.Invariant(
                    $"{name},{n},{elapsed.TotalNanoseconds / n:F2},{(double)allocated / n:F3},{used.TotalNanoseconds / n:F2}"
                )
            );
            GC.KeepAlive(sink);
        }
        Measure("sink", () => sink = cmd);
        Measure("array", () => sink = new byte[256]);
        Measure("cwd", () => sink = Directory.GetCurrentDirectory(), 2000);
        Measure("wrap", () => sink = Cli.Wrap("dummy"), 2000);
        Measure("with", () => sink = cmd.WithArguments("echo"));
        Measure("chain", () =>
            sink = cmd.WithArguments("echo")
                .WithWorkingDirectory(".")
                .WithStandardOutputPipe(target)
                .WithStandardErrorPipe(target)
        );
        Measure("escape", () => sink = ArgumentsBuilder.Escape("ordinary"));
        Measure("quoted", () => sink = ArgumentsBuilder.Escape(Tokens[4]));
        Measure("argv", () => sink = cmd.WithArguments(Tokens));
        Measure("env", () => sink = cmd.WithEnvironmentVariables(b => b.Set("X", "1")));
        Measure("linked", () =>
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(signal.Token);
            sink = cts;
        });
        Measure("join", () => sink = Task.WhenAll(completed, completed, completed, completed));
        Measure("whenEach", () =>
        {
            var e = Task.WhenEach(completed, completed, completed, completed).GetAsyncEnumerator();
            while (e.MoveNextAsync().Result)
                sink = e.Current;
            e.DisposeAsync().GetAwaiter().GetResult();
        });
        Measure("target", () => sink = PipeTarget.ToStream(dest, false));
        Measure("result", () => sink = new CommandResult(0, default, default));
        Measure("event", () => sink = new CliWrap.EventStream.StandardOutputCommandEvent("x"));
        Measure(
            "asyncArray",
            () => Task.Run(() => sink = new byte[256]).GetAwaiter().GetResult(),
            2000
        );
        var chunk = PipeSource.FromBytes(data.AsMemory(0, 4096));
        Measure("rawChunk", () =>
        {
            dest.Position = 0;
            dest.WriteAsync(data.AsMemory(0, 4096)).GetAwaiter().GetResult();
            if (
                dest.Position != 4096
                || !dest.GetBuffer().AsSpan(0, 4096).SequenceEqual(data.AsSpan(0, 4096))
            )
                throw new InvalidDataException();
        });
        Measure("chunk", () =>
        {
            dest.Position = 0;
            chunk.CopyToAsync(dest).GetAwaiter().GetResult();
            if (
                dest.Position != 4096
                || !dest.GetBuffer().AsSpan(0, 4096).SequenceEqual(data.AsSpan(0, 4096))
            )
                throw new InvalidDataException();
        });
        Measure(
            "copy1MiB",
            () =>
            {
                source.Position = dest.Position = 0;
                target.CopyFromAsync(source).GetAwaiter().GetResult();
                if (dest.Position != data.Length || !dest.GetBuffer().AsSpan().SequenceEqual(data))
                    throw new InvalidDataException();
            },
            256
        );
    }
}
