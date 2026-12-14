using System.Diagnostics;
using Jolly2DEngine.Controls.JollyCodeEditor;

CodeDocument document = new();
Random random = new(42);
string expected = "";
for (int i = 0; i < 2000; i++)
{
    int offset = random.Next(expected.Length + 1);
    int count = random.Next(Math.Min(10, expected.Length - offset) + 1);
    string value = i % 3 == 0 ? "abc\n" : "xyz";
    document.Replace(offset, count, value);
    expected = expected.Remove(offset, count).Insert(offset, value);
    if (document.ToString() != expected || document.LineCount != expected.Split('\n').Length)
    {
        throw new InvalidOperationException($"Edit mismatch at {i}");
    }
    string[] lines = expected.Split('\n');
    for (int line = 0; line < lines.Length; line++)
    {
        if (document.GetLine(line) != lines[line])
        {
            throw new InvalidOperationException($"Line mismatch at {line}");
        }
    }
}
Console.WriteLine("PASS: randomized edits and line retrieval");
Stopwatch timer = Stopwatch.StartNew();
document.Load(string.Concat(Enumerable.Repeat("public int Value = 123;\n", 100000)));
Console.WriteLine($"Load: {timer.ElapsedMilliseconds} ms");
timer.Restart();
for (int i = 0; i < 1000; i++)
{
    document.GetLine(random.Next(document.LineCount));
}
Console.WriteLine($"1000 random line reads: {timer.Elapsed.TotalMilliseconds:F2} ms");

Jolly2DEngine.Controls.JollyHexEditor.BinaryDocument binary = new(new byte[] { 0, 255, 13, 10 });
binary.Replace(1, 2, new byte[] { 128, 42, 7 });
if (!binary.ToArray().SequenceEqual(new byte[] { 0, 128, 42, 7, 10 })) throw new InvalidOperationException("Binary replace failed");
binary.Undo();
if (!binary.ToArray().SequenceEqual(new byte[] { 0, 255, 13, 10 })) throw new InvalidOperationException("Binary undo failed");
binary.Redo();
if (binary.Length != 5) throw new InvalidOperationException("Binary redo failed");
Console.WriteLine("PASS: binary replace, undo and redo");
