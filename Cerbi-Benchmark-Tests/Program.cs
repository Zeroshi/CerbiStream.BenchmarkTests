using BenchmarkDotNet.Running;
using System.Reflection;

public static class Program
{
    public static void Main(string[] args)
    {
        if (args is { Length: > 0 } && string.Equals(args[0], "verify", StringComparison.OrdinalIgnoreCase))
        {
            CerbiBenchmark.Verify.Run();
            return;
        }

        // No args => full suite. Any BDN CLI args (filter/exporters/artifacts) go through the switcher.
        if (args is null || args.Length == 0)
        {
            Console.WriteLine("Running the complete RealSinkBenchmarks suite (real providers + real sinks).");
            BenchmarkRunner.Run<CerbiBenchmark.RealSinkBenchmarks>();
            return;
        }

        Console.WriteLine("Running BenchmarkDotNet with the provided CLI arguments.");
        BenchmarkSwitcher.FromAssembly(Assembly.GetExecutingAssembly()).Run(args);
    }
}
