using System.Diagnostics;
using System.Threading.Tasks;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;

namespace CliWrap.Tests.Dummy.Commands;

// Leave both inherited output handles open in a short-lived grandchild.
[Command("inherit")]
public partial class InheritCommand : ICommand
{
    public ValueTask ExecuteAsync(IConsole console)
    {
        using var child = Process.Start(
            new ProcessStartInfo(Program.FilePath)
            {
                UseShellExecute = false,
                ArgumentList = { "echo", "--target", "both", "--", "inherited" },
            }
        );
        return default;
    }
}
