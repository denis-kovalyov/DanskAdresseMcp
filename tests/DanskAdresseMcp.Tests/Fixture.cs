namespace DanskAdresseMcp.Tests;

/// <summary>Recorded real API responses in Fixtures/ (see its README).</summary>
internal static class Fixture
{
    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
