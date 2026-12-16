using System.Reflection;

namespace Poe2Pricer.Check;

// Marks a check: a method without parameters (static or not, public or not) that passes when
// it returns and fails by an exception. The checks of one subject stand in one class.
[AttributeUsage(AttributeTargets.Method)]
public sealed class FactAttribute : Attribute;

// What a check states. Equal shows both values when they differ; a thrown exception of
// another kind than the wanted one is the failure.
public static class That
{
    public static void True(bool condition, string? because = null)
    {
        if (!condition)
            throw new Exception(because ?? "expected true");
    }

    public static void False(bool condition, string? because = null) => True(!condition, because);

    public static void Null(object? value, string? because = null)
    {
        if (value is not null)
            throw new Exception(because ?? $"expected null, got {value}");
    }

    public static T NotNull<T>(T? value, string? because = null) where T : class =>
        value ?? throw new Exception(because ?? "expected a value, got null");

    public static void Equal<T>(T expected, T actual, string? because = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception(because is null ? $"expected {Show(expected)}, got {Show(actual)}" : $"{because}: expected {Show(expected)}, got {Show(actual)}");
    }

    public static void Equal<T>(IEnumerable<T> expected, IEnumerable<T> actual, string? because = null)
    {
        var wanted = expected.ToArray();
        var got = actual.ToArray();
        if (!wanted.SequenceEqual(got))
            throw new Exception(because is null ? $"expected [{string.Join(", ", wanted.Select(Show))}], got [{string.Join(", ", got.Select(Show))}]" : $"{because}: expected [{string.Join(", ", wanted.Select(Show))}], got [{string.Join(", ", got.Select(Show))}]");
    }

    public static TException Throws<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException e) when (e.GetType() == typeof(TException))
        {
            return e;
        }
        catch (Exception e)
        {
            throw new Exception($"expected {typeof(TException).Name}, got {e.GetType().Name}: {e.Message}");
        }
        throw new Exception($"expected {typeof(TException).Name}, nothing was thrown");
    }

    private static string Show<T>(T value) => value switch
    {
        null => "null",
        string s => "\"" + s + "\"",
        _ => value.ToString() ?? "",
    };
}

// Runs every [Fact] of this program: each on its own, all of them even when one fails, and
// names the failures at the end. The exit code is 1 when one failed — what the workflows
// look at. A filter on the command line runs the checks whose full name contains it.
public static class Check
{
    public static int Main(string[] filter)
    {
        var facts = typeof(FactAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
            .Where(method => method.GetCustomAttribute<FactAttribute>() is not null)
            .Select(method => (Method: method, Name: method.DeclaringType!.Name + "." + method.Name))
            .Where(fact => filter.Length == 0 || filter.Any(part => fact.Name.Contains(part, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(fact => fact.Name, StringComparer.Ordinal)
            .ToArray();

        // No check at all is a failure, not a pass: a filter that matches nothing, or a
        // build without the checks, must not look green.
        if (facts.Length == 0)
        {
            Console.Error.WriteLine("No check found" + (filter.Length > 0 ? $" for {string.Join(" ", filter)}" : "") + ".");
            return 1;
        }
        int failed = 0;
        var failures = new List<string>();
        foreach (var (method, name) in facts)
        {
            try
            {
                var instance = method.IsStatic ? null : Activator.CreateInstance(method.DeclaringType!);
                method.Invoke(instance, null);
                Console.WriteLine($"ok    {name}");
            }
            catch (Exception e)
            {
                failed++;
                failures.Add(name);
                Console.WriteLine($"FAIL  {name}: {e.InnerException ?? e}");
            }
        }
        Console.WriteLine();
        Console.WriteLine(failed == 0 ? $"{facts.Length} checks passed." : $"{failed} of {facts.Length} checks FAILED: {string.Join(", ", failures)}");
        return failed == 0 ? 0 : 1;
    }
}
