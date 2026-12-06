using Rh.MessageFormat.CldrGenerator.Generators;
using Rh.MessageFormat.CldrGenerator.Tests.Integration.Fixtures;

namespace Rh.MessageFormat.CldrGenerator.Tests.Integration.Tests;

/// <summary>
/// Locales of an optional package whose data is the same as their CLDR parent's use the parent's class.
/// </summary>
[Collection("Integration")]
public class SharedLocaleDataTests : IDisposable
{
    private readonly CldrTestFixture _fixture;
    private readonly TestDirectoryManager _directoryManager;

    public SharedLocaleDataTests(CldrTestFixture fixture)
    {
        _fixture = fixture;
        _directoryManager = new TestDirectoryManager();
    }

    [Fact]
    public async Task WriteAsync_LocaleLikeItsParent_UsesTheParentClass()
    {
        var outputDir = _directoryManager.CreateTempDirectory();
        var locales = new[]
        {
            Locale("en", "A"),
            Locale("en-001", "B"),
            Locale("en-AU", "B"), // parent en-001 from parentLocales
            Locale("en-GB", "C"), // parent en-001, other data
            Locale("de", "D"),
            Locale("de-AT", "D") // parent de by its subtags
        };

        var classes = (await SharedLocaleData.WriteAsync(_fixture.Config, _fixture.TestDataPath, outputDir, locales,
            CancellationToken.None)).ToDictionary(l => l.Locale, l => l.ClassName);

        Assert.Equal("Data_en", classes["en"]);
        Assert.Equal("Data_en_001", classes["en-001"]);
        Assert.Equal("Data_en_001", classes["en-AU"]);
        Assert.Equal("Data_en_GB", classes["en-GB"]);
        Assert.Equal("Data_de", classes["de-AT"]);
        Assert.Equal(
            new[] { "Data_de.g.cs", "Data_en.g.cs", "Data_en_001.g.cs", "Data_en_GB.g.cs" },
            Directory.GetFiles(outputDir).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal));
    }

    [Fact]
    public async Task WriteAsync_ParentWithoutData_ComparesWithTheNextAncestor()
    {
        var outputDir = _directoryManager.CreateTempDirectory();
        var locales = new[] { Locale("en", "A"), Locale("en-IN", "A") }; // en-IN → en-001 (not generated) → en

        var classes = (await SharedLocaleData.WriteAsync(_fixture.Config, _fixture.TestDataPath, outputDir, locales,
            CancellationToken.None)).ToDictionary(l => l.Locale, l => l.ClassName);

        Assert.Equal("Data_en", classes["en-IN"]);
        Assert.Single(Directory.GetFiles(outputDir));
    }

    private static GeneratedLocale Locale(string locale, string data)
    {
        return new GeneratedLocale(locale, "Data_" + locale.Replace('-', '_'), "// " + locale, data);
    }

    public void Dispose()
    {
        _directoryManager.Dispose();
    }
}
