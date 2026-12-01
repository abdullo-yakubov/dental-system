using System.Xml.Linq;

namespace DentalLocal.Integration.Tests.Features;

public class LocalizationResourcesTests
{
    [Theory]
    [InlineData("SharedResource.resx")]
    [InlineData("SharedResource.tg.resx")]
    [InlineData("SharedResource.en.resx")]
    public void ResourceKeys_AreUniqueAndIntegrityMessageHasBothCounts(string fileName)
    {
        var repoRoot = FindRepoRoot();
        var path = Path.Combine(repoRoot, "src", "DentalLocal.Client", "Resources", fileName);
        var document = XDocument.Load(path);
        var entries = document.Root!.Elements("data").ToList();
        var duplicateNames = entries
            .Select(entry => (string?)entry.Attribute("name"))
            .GroupBy(name => name)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();

        Assert.Empty(duplicateNames);

        var message = entries.Single(entry => (string?)entry.Attribute("name") == "Notif_FileIntegrityIssue")
            .Element("value")?.Value;
        Assert.Contains("{0}", message);
        Assert.Contains("{1}", message);
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DentalLocal.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new DirectoryNotFoundException("DentalLocal.slnx not found.");
    }
}
