using BenchmarkDotNet.Running;
using System.Reflection;

public class Program
{
    public static void Main(string[] args)
    {
        if (args is null || args.Length == 0)
        {
            Console.WriteLine("Running the complete PopularLoggerBenchmarks suite.");
            BenchmarkRunner.Run<CerbiBenchmark.PopularLoggerBenchmarks>();
            return;
        }

        Console.WriteLine("Running the requested filtered benchmark selection.");
        BenchmarkSwitcher.FromAssembly(Assembly.GetExecutingAssembly()).Run(args);
    }
}
