using BenchmarkDotNet.Running;
using System.Reflection;

public class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine(">>> Running PopularLoggerBenchmarks. PR smoke runs prove discovery/execution only; full performance numbers require the dedicated full benchmark run.");

        BenchmarkSwitcher.FromAssembly(Assembly.GetExecutingAssembly()).Run(args);
    }
}
