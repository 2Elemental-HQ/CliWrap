using System.Diagnostics;
using System.Text;
using CliWrap;
using CliWrap.EventStream;

static partial class Probe
{
    const int Lines = 8192,
        Block = 4096;
    static readonly string Host = Environment.ProcessPath!;
    const string Child = "release/Probe.dll";

    static void ChildMain(string[] args)
    {
        if (args[1] == "short")
            return;
        using var output = Console.OpenStandardOutput();
        using var error = Console.OpenStandardError();
        if (args[1] == "events")
        {
            var batch = Encoding.ASCII.GetBytes(
                string.Concat(Enumerable.Repeat("0123456789abcdef\n", 128))
            );
            for (var i = 0; i < Lines / 128; i++)
            {
                output.Write(batch);
                error.Write(batch);
            }
            return;
        }
        using var input = Console.OpenStandardInput();
        if (args[1] == "document")
        {
            if (args.Length != 6 || args[3] != "" || args[4] != "é \"日\"" || args[5] != "tail \\")
                throw new InvalidDataException();
            using var raw = new MemoryStream();
            input.CopyTo(raw);
            output.Write(
                Encoding.UTF8.GetBytes(
                    $"<!doctype html><title>{args[2]}</title><pre>{Convert.ToHexString(raw.ToArray())}</pre>"
                )
            );
            error.Write("ok\n"u8);
            return;
        }
        var block = new byte[Block];
        int n;
        while ((n = input.Read(block)) != 0)
        {
            output.Write(block, 0, n);
            error.Write(block, 0, n);
        }
    }

    sealed class Trial(string name, bool direct)
    {
        readonly byte[] input = new byte[
            name is "duplex" or "soak" ? 8 * 1024 * 1024
            : name == "document" ? 8192
            : 0
        ];
        readonly int repeats = name == "soak" ? 64 : 1;
        readonly byte[] stdout = new byte[Block],
            stderr = new byte[Block];
        readonly string[] tokens =
            name == "document"
                ? [Child, "child", name, "", "", "é \"日\"", "tail \\"]
                : [Child, "child", name];
        byte[] expectedOut = [],
            expectedErr = [];
        Command? reusable;
        string arguments = "";
        readonly string workingDirectory = Directory.GetCurrentDirectory();
        public int Pid;
        public long First,
            Last,
            MiddleBytes;
        int progress;

        public void Prepare(int index)
        {
            if (index == -1)
                new Random(17).NextBytes(input);
            if (name == "document")
            {
                tokens[3] = $"sample {index}";
                expectedOut = Encoding.UTF8.GetBytes(
                    "<!doctype html><title>"
                        + tokens[3]
                        + "</title><pre>"
                        + Convert.ToHexString(input)
                        + "</pre>"
                );
                expectedErr = "ok\n"u8.ToArray();
                // Direct Process receives the same raw string, without using CliWrap for quoting.
                arguments =
                    Child
                    + " child document \""
                    + tokens[3]
                    + "\" \"\" \"é \\\"日\\\"\" \"tail \\\\\"";
            }
            else if (index == -1)
            {
                arguments = string.Join(' ', tokens);
                expectedOut = expectedErr = input;
                if (!direct)
                    reusable = Build();
            }
            Pid = 0;
            progress = 0;
            First = Last = MiddleBytes = 0;
        }

        Command Build()
        {
            var cmd = Cli.Wrap(Host).WithArguments(tokens);
            if (name is "short" or "events")
                return cmd;
            return cmd.WithStandardInputPipe(PipeSource.Create(Send))
                .WithStandardOutputPipe(
                    PipeTarget.Create((s, ct) => Drain(s, stdout, expectedOut, ct))
                )
                .WithStandardErrorPipe(
                    PipeTarget.Create((s, ct) => Drain(s, stderr, expectedErr, ct))
                );
        }

        async Task Send(Stream stream, CancellationToken token)
        {
            for (int j = 0; j < repeats; j++)
            {
                for (int i = 0; i < input.Length; i += Block)
                    await stream.WriteAsync(input.AsMemory(i, Block), token);
            }
        }

        async Task Drain(Stream stream, byte[] buffer, byte[] expected, CancellationToken token)
        {
            int offset = 0,
                n;
            for (int j = 0; j < repeats; j++)
            {
                offset = 0;
                while (offset < expected.Length)
                {
                    var count = Math.Min(buffer.Length, expected.Length - offset);
                    n = await stream.ReadAsync(buffer.AsMemory(0, count), token);
                    if (n == 0 || !buffer.AsSpan(0, n).SequenceEqual(expected.AsSpan(offset, n)))
                        throw new InvalidDataException();
                    offset += n;
                    if (name is "duplex" or "soak")
                        Observe(n, input.Length * repeats);
                }
            }
            if (await stream.ReadAsync(buffer, token) != 0)
                throw new InvalidDataException();
        }

        void Observe(int n, int size)
        {
            int end = Interlocked.Add(ref progress, n);
            if (end >= size / 2 && end - n < size / 2)
            {
                MiddleBytes = GC.GetTotalAllocatedBytes(true);
                First = Stopwatch.GetTimestamp();
            }
            if (end >= size * 3 / 2 && end - n < size * 3 / 2)
            {
                Last = Stopwatch.GetTimestamp();
                MiddleBytes = GC.GetTotalAllocatedBytes(true) - MiddleBytes;
            }
        }

        void Check(string line)
        {
            if (line != "0123456789abcdef")
                throw new InvalidDataException();
            Observe(1, Lines);
        }

        async Task ReadLines(StreamReader reader, CancellationToken token)
        {
            int count = 0;
            while (await reader.ReadLineAsync(token) is { } line)
            {
                Check(line);
                count++;
            }
            if (count != Lines)
                throw new InvalidDataException();
        }

        async Task Direct(CancellationToken token)
        {
            var info = new ProcessStartInfo(Host, arguments)
            {
                WorkingDirectory =
                    name == "document" ? Directory.GetCurrentDirectory() : workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            if (OperatingSystem.IsLinux())
                info.KillOnParentExit = true;
            using var p = Process.Start(info)!;
            Pid = p.Id;
            using var reg = token.Register(() =>
            {
                if (!p.HasExited)
                    p.Kill(true);
            });
            try
            {
                if (name == "short")
                {
                    p.StandardInput.BaseStream.Close();
                    p.StandardOutput.BaseStream.Close();
                    p.StandardError.BaseStream.Close();
                }
                else
                {
                    var a =
                        name == "events"
                            ? ReadLines(p.StandardOutput, token)
                            : Drain(p.StandardOutput.BaseStream, stdout, expectedOut, token);
                    var b =
                        name == "events"
                            ? ReadLines(p.StandardError, token)
                            : Drain(p.StandardError.BaseStream, stderr, expectedErr, token);
                    await Send(p.StandardInput.BaseStream, token);
                    p.StandardInput.BaseStream.Close();
                    await Task.WhenAll(a, b);
                }
                await p.WaitForExitAsync();
                if (p.ExitCode != 0)
                    throw new InvalidDataException();
            }
            finally
            {
                if (!p.HasExited)
                    p.Kill(true);
                await p.WaitForExitAsync();
            }
        }

        public async Task Run(CancellationToken token)
        {
            if (direct)
            {
                await Direct(token);
                return;
            }
            var cmd = reusable ?? Build();
            if (name != "events")
            {
                var task = cmd.ExecuteAsync(token);
                Pid = task.ProcessId;
                if ((await task).ExitCode != 0)
                    throw new InvalidDataException();
                return;
            }
            int a = 0,
                b = 0;
            bool done = false;
            await foreach (var e in cmd.ListenAsync(token))
            {
                switch (e)
                {
                    case StartedCommandEvent s:
                        Pid = s.ProcessId;
                        break;
                    case StandardOutputCommandEvent o:
                        Check(o.Text);
                        a++;
                        break;
                    case StandardErrorCommandEvent r:
                        Check(r.Text);
                        b++;
                        break;
                    case ExitedCommandEvent x:
                        done = x.ExitCode == 0;
                        break;
                }
            }
            if (!done || a != Lines || b != Lines)
                throw new InvalidDataException();
        }
    }
}
