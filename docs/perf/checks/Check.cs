using System.Text;
using CliWrap;
using CliWrap.Builders;

static class Check
{
    static object? sink;

    static void CheckAllocation(string name, Action action)
    {
        for (int i = 0; i < 2000; i++)
            action();
        long all = GC.GetTotalAllocatedBytes(true);
        long current = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50000; i++)
            action();
        long local = GC.GetAllocatedBytesForCurrentThread() - current;
        long total = GC.GetTotalAllocatedBytes(true) - all;
        Console.WriteLine($"{name},50000,{local},{total}");
        GC.KeepAlive(sink);
    }

    static void Main(string[] args)
    {
        if (args[0] == "documents")
        {
            Documents();
            return;
        }

        var bytes = new byte[4096];
        new Random(17).NextBytes(bytes);
        var source = PipeSource.FromBytes(bytes);
        using var buffer = new MemoryStream(4096);
        CheckAllocation("array", () => sink = new byte[256]);
        CheckAllocation("escape", () => sink = ArgumentsBuilder.Escape("ordinary"));
        CheckAllocation("chunk", () =>
        {
            buffer.Position = 0;
            var copy = source.CopyToAsync(buffer);
            if (
                !copy.IsCompletedSuccessfully
                || buffer.Position != bytes.Length
                || !buffer.GetBuffer().AsSpan().SequenceEqual(bytes)
            )
                throw new InvalidDataException();
        });
    }

    // Untimed boundary check using different adapters and validation after EOF.
    static void Documents()
    {
        foreach (int length in new[] { 4095, 4096, 8168, 8191, 8192, 8193, 16384, 65537 })
        {
            var input = new byte[length];
            new Random(17).NextBytes(input);
            var expected = Encoding.UTF8.GetBytes(
                "<!doctype html><title>sample 5</title><pre>"
                    + Convert.ToHexString(input)
                    + "</pre>"
            );
            int failures = 0;
            for (int i = 0; i < 25; i++)
            {
                using var output = new MemoryStream();
                using var error = new MemoryStream();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                var cmd = Cli.Wrap(Environment.ProcessPath!)
                    .WithArguments([
                        "release/Probe.dll",
                        "child",
                        "document",
                        "sample 5",
                        "",
                        "é \"日\"",
                        "tail \\",
                    ])
                    .WithStandardInputPipe(PipeSource.FromBytes(input))
                    .WithStandardOutputPipe(PipeTarget.ToStream(output))
                    .WithStandardErrorPipe(PipeTarget.ToStream(error))
                    .WithValidation(CommandResultValidation.None);
                var result = cmd.ExecuteAsync(timeout.Token).GetAwaiter().GetResult();
                if (
                    result.ExitCode != 0
                    || !output.ToArray().AsSpan().SequenceEqual(expected)
                    || !error.ToArray().AsSpan().SequenceEqual("ok\n"u8)
                )
                {
                    failures++;
                    Console.Error.WriteLine(
                        $"{length},{i},{result.ExitCode},{output.Length},{error.Length}"
                    );
                }
            }
            Console.WriteLine($"{length},25,{failures}");
        }
    }
}
