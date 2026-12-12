namespace GitcgSkia.Preview;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var (options, error) = PreviewCliOptions.Parse(args);
        if (error is not null || options is null)
        {
            await Console.Error.WriteLineAsync(error ?? "Invalid arguments.");
            return 1;
        }

        return await PreviewRunner.RunAsync(options, Console.Out, Console.Error);
    }
}
