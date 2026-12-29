using System.Reflection;

namespace WhipCursor.Engine.Tests;

public class EngineAssemblyTests
{
    [Fact]
    public void Engine_DoesNotReferenceWindowsOnlyLibraries()
    {
        var names = Assembly.Load("WhipCursor.Engine").GetReferencedAssemblies().Select(a => a.Name!);

        Assert.DoesNotContain(names, n =>
            n.StartsWith("System.Windows", StringComparison.Ordinal)
            || n.StartsWith("Presentation", StringComparison.Ordinal)
            || n is "WindowsBase" or "System.Drawing.Common" or "NAudio.Wasapi" or "Microsoft.Win32.Registry");
    }
}
