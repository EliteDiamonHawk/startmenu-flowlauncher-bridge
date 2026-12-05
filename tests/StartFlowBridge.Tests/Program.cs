using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace StartFlowBridge.Tests;

internal static class Program
{
    private static int Main()
    {
        var testClasses = Assembly.GetExecutingAssembly()
            .GetTypes()
            .Where(type => type.GetCustomAttribute<TestClassAttribute>() is not null)
            .ToArray();
        var total = 0;
        var failures = 0;

        foreach (var testClass in testClasses)
        {
            var instance = Activator.CreateInstance(testClass)
                ?? throw new InvalidOperationException($"Could not create {testClass.FullName}.");

            foreach (var method in testClass.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (method.GetCustomAttribute<TestMethodAttribute>() is null)
                {
                    continue;
                }

                total++;
                try
                {
                    method.Invoke(instance, null);
                    Console.WriteLine($"PASS {testClass.Name}.{method.Name}");
                }
                catch (TargetInvocationException exception)
                {
                    failures++;
                    Console.Error.WriteLine($"FAIL {testClass.Name}.{method.Name}: {exception.InnerException?.Message ?? exception.Message}");
                }
            }
        }

        Console.WriteLine($"{total - failures}/{total} tests passed.");
        return failures == 0 ? 0 : 1;
    }
}
