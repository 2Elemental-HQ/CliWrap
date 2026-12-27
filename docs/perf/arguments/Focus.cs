using System.Diagnostics;
using System.Text;
using CliWrap;
using CliWrap.Builders;

static class Focus
{
    static object? sink;

    static void Main(string[] args)
    {
        if (args[0] == "documents")
        {
            for (int i = -1; i <= 5; i++)
            {
                GC.GetTotalMemory(true);
                Document(args[1], args[2], i).GetAwaiter().GetResult();
            }
            return;
        }

        if (args[0] == "controls")
        {
            byte[] expected = new byte[8193];
            byte[] corrupt = new byte[8193];
            corrupt[4096] = 1;
            Console.WriteLine(Compare(expected, expected[..4096]));
            Console.WriteLine(Compare(expected, corrupt));
            Console.WriteLine(Compare(expected, new byte[8194]));
            Console.WriteLine(Compare(expected, expected));
            return;
        }

        string[] tokens = ["echo", "", "a b", "é日", "a\\\"b", "end space\\"];
        var cmd = Cli.Wrap("dummy");
        Measure("array", () => sink = new byte[256]);
        Measure("escape", () => sink = ArgumentsBuilder.Escape("ordinary"));
        Measure("argv", () => sink = cmd.WithArguments(tokens));

        void Measure(string name, Action action)
        {
            for (int i = 0; i < 1000; i++)
                action();
            GC.Collect();
            const int N = 50000;
            var bytes = GC.GetTotalAllocatedBytes(true);
            var start = Stopwatch.GetTimestamp();
            for (int i = 0; i < N; i++)
                action();
            var elapsed = Stopwatch.GetElapsedTime(start);
            var allocated = GC.GetTotalAllocatedBytes(true) - bytes;
            GC.KeepAlive(sink);
            Console.WriteLine(
                FormattableString.Invariant(
                    $"micro,{args[1]},{args[2]},{name},{N},{elapsed.TotalNanoseconds / N:F2},{allocated}"
                )
            );
        }
    }

    static string Compare(byte[] expected, byte[] actual)
    {
        int common = Math.Min(expected.Length, actual.Length);
        int i = 0;
        while (i < common && expected[i] == actual[i])
            i++;
        var kind =
            i < common ? "mismatch"
            : actual.Length < expected.Length ? "earlyEOF"
            : actual.Length > expected.Length ? "extra"
            : "ok";
        return $"{expected.Length},{actual.Length},{kind},{(kind == "ok" ? -1 : i)}";
    }

    static async Task Document(string arm, string block, int index)
    {
        const string Child = "release/Probe.dll";
        var title = $"sample {index}";
        var input = new byte[8192];
        new Random(17).NextBytes(input);
        var expected = Encoding.UTF8.GetBytes(
            $"<!doctype html><title>{title}</title><pre>{Convert.ToHexString(input)}</pre>"
        );
        var raw = Child + " child document \"" + title + "\" \"\" \"é \\\"日\\\"\" \"tail \\\\\"";
        var sent = 0;
        var order = 0;
        var stdout = new Capture(expected.Length);
        var stderr = new Capture(3);
        string write = "pending",
            status = "complete";
        int? exit = null;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        string[] tokens = [Child, "child", "document", title, "", "é \"日\"", "tail \\"];
        var cmd = Cli.Wrap(Environment.ProcessPath!)
            .WithArguments(tokens)
            .WithValidation(CommandResultValidation.None)
            .WithStandardInputPipe(
                PipeSource.Create(
                    async (stream, token) =>
                    {
                        try
                        {
                            while (sent < input.Length)
                            {
                                await stream.WriteAsync(input.AsMemory(sent, 4096), token);
                                sent += 4096;
                            }
                            write = "ok";
                        }
                        catch (Exception ex)
                        {
                            write = ex.GetType().Name;
                            throw;
                        }
                    }
                )
            )
            .WithStandardOutputPipe(PipeTarget.Create((s, ct) => Drain(stdout, s, ct)))
            .WithStandardErrorPipe(PipeTarget.Create((s, ct) => Drain(stderr, s, ct)));

        try
        {
            exit = (await cmd.ExecuteAsync(timeout.Token)).ExitCode;
        }
        catch (Exception ex)
        {
            status = ex.GetType().Name;
        }

        // Check after both readers finish so a bad byte cannot trigger a kill and hide the exit.
        Console.WriteLine(
            $"document,{arm},{block},{index},{cmd.Arguments == raw},{sent},{write},"
                + $"{Compare(expected, stdout.Bytes.ToArray())},{stdout.Status},{stdout.Order},"
                + $"{Compare("ok\n"u8.ToArray(), stderr.Bytes.ToArray())},{stderr.Status},{stderr.Order},"
                + $"{exit},{status},{timeout.IsCancellationRequested}"
        );

        async Task Drain(Capture target, Stream stream, CancellationToken token)
        {
            var buffer = new byte[4096];
            try
            {
                while (true)
                {
                    var remaining = target.Expected - (int)target.Bytes.Length;
                    var count = remaining > 0 ? Math.Min(buffer.Length, remaining) : buffer.Length;
                    int n = await stream.ReadAsync(buffer.AsMemory(0, count), token);
                    if (n == 0)
                        break;
                    target.Bytes.Write(buffer, 0, n);
                }
                target.Status = "eof";
            }
            catch (Exception ex)
            {
                target.Status = ex.GetType().Name;
                throw;
            }
            finally
            {
                target.Order = Interlocked.Increment(ref order);
            }
        }
    }

    sealed class Capture(int expected)
    {
        public readonly int Expected = expected;
        public readonly MemoryStream Bytes = new(expected);
        public string Status = "pending";
        public int Order;
    }
}
