using System.Diagnostics;
using System.Runtime.InteropServices;

static partial class Probe
{
    // Darwin and Linux arm64: two timevals followed by ru_maxrss.
    [DllImport("libc")]
    static extern unsafe int getrusage(int who, long* data);

    static unsafe (long Cpu, long Peak) Usage(int who)
    {
        long* buf = stackalloc long[32];
        if (getrusage(who, buf) != 0)
            throw new InvalidOperationException();
        return (
            (buf[0] + buf[2]) * 1000000 + buf[1] + buf[3],
            buf[4] * (OperatingSystem.IsLinux() ? 1024 : 1)
        );
    }

    static int Fds() =>
        Directory.GetFiles(OperatingSystem.IsLinux() ? "/proc/self/fd" : "/dev/fd").Length;

    static void Sample(string arm, string block, string name, int reps)
    {
        var trial = new Trial(name, arm == "direct");
        for (int i = -1; i <= reps; i++)
        {
            trial.Prepare(i);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            int fd = Fds();
            long live = GC.GetTotalMemory(true);
            var child = Usage(-1);
            var self = Usage(0);
            int g0 = GC.CollectionCount(0),
                g1 = GC.CollectionCount(1),
                g2 = GC.CollectionCount(2);
            long before = GC.GetTotalAllocatedBytes(true);
            long start = Stopwatch.GetTimestamp();
            trial.Run(timeout.Token).GetAwaiter().GetResult();
            var elapsed = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            long bytes = GC.GetTotalAllocatedBytes(true) - before;
            var cpu = Usage(0);
            var worker = Usage(-1);
            g0 = GC.CollectionCount(0) - g0;
            g1 = GC.CollectionCount(1) - g1;
            g2 = GC.CollectionCount(2) - g2;
            if (trial.Pid <= 0)
                throw new InvalidDataException();
            try
            {
                using var process = Process.GetProcessById(trial.Pid);
                if (!process.HasExited)
                    throw new InvalidOperationException();
            }
            catch (ArgumentException) { }
            var middle = Stopwatch.GetElapsedTime(trial.First, trial.Last).TotalMicroseconds;
            long after = GC.GetTotalMemory(true);
            Console.WriteLine(
                FormattableString.Invariant(
                    $"{arm},{block},{name},{i},{elapsed:F2},{bytes},{cpu.Cpu - self.Cpu},{worker.Cpu - child.Cpu},{cpu.Peak},{worker.Peak},{live},{after},{fd},{Fds()},{g0},{g1},{g2},{middle:F2},{trial.MiddleBytes}"
                )
            );
        }
    }
}
