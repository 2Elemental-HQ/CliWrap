using System.Security.Cryptography;
using CliWrap;
using CliWrap.Builders;

var command = Cli.Wrap(Environment.ProcessPath!);
using var data = new MemoryStream();
using var writer = new BinaryWriter(data);
int count = 0;
void Visit(string token)
{
    count++;
    writer.Write(ArgumentsBuilder.Escape(token));
    writer.Write(command.WithArguments(["", "a", token, "b c", ""]).Arguments);
    writer.Write(command.WithArguments(["", token, "raw"], false).Arguments);
    if (token.Length < 5)
    {
        foreach (var c in "x \t\"\\é日\u2003")
            Visit(token + c);
    }
}
Visit("");
writer.Flush();
Console.WriteLine($"{count},{Convert.ToHexString(SHA256.HashData(data.ToArray()))}");
