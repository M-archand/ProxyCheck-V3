using System.Text.Json;

namespace ProxyCheck.Tests;

/// <summary>
/// Reads the recorded answers of the API from the output directory
/// </summary>
public static class RecordedAnswers
{
    public static string Read(string fileName)
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Responses", fileName));

    public static string ReadEntry(string fileName, string address)
    {
        using var document = JsonDocument.Parse(Read(fileName));
        return document.RootElement.GetProperty(address).GetRawText();
    }
}
