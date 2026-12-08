namespace MiniSales.Services;

public static class CodeGen
{
    private static int _seq;

    public static string Next(string prefix)
    {
        var seq = (Interlocked.Increment(ref _seq) & 0xFFFF) % 10000;
        return $"{prefix}{DateTime.Now:yyMMddHHmmss}{seq:D4}";
    }
}
