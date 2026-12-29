using EasyDownload.Services;
using System.Text.Json;
using Xunit;

namespace EasyDownload.Tests;

public sealed class UpdateServiceTests
{
    [Theory]
    [InlineData("2.1.0", "2.1.0", 0)]
    [InlineData("2.2.0", "2.1.0", 1)]
    [InlineData("2.0.0", "2.1.0", -1)]
    [InlineData("v2.2.0", "2.1.0", 1)]
    [InlineData("not-a-version", "2.1.0", -1)]
    public void CompareVersions_ReturnsExpectedResult(string left, string right, int expected)
        => Assert.Equal(expected, Math.Sign(UpdateService.CompareVersions(left, right)));

    [Fact]
    public void VerifySha256_MatchingFile_ReturnsTrue()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "matching");
            var hash = UpdateService.ComputeSha256(path);
            Assert.True(UpdateService.VerifySha256(path, hash));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void VerifySha256_DifferentFile_ReturnsFalse()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "different");
            Assert.False(UpdateService.VerifySha256(path, new string('0', 64)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void FindSetupAssetUrl_OnlyOtherExe_ReturnsNull()
    {
        using var doc = JsonDocument.Parse("""[{"name":"EasyDownload-Portable.zip","browser_download_url":"https://example.test/portable"}]""");
        Assert.Null(UpdateService.FindSetupAssetUrl(doc.RootElement));
    }

    [Fact]
    public void FindSetupAssetUrl_SetupExe_ReturnsUrl()
    {
        using var doc = JsonDocument.Parse("""[{"name":"EasyDownload-Setup-2.1.0.exe","browser_download_url":"https://example.test/setup.exe"}]""");
        Assert.Equal("https://example.test/setup.exe", UpdateService.FindSetupAssetUrl(doc.RootElement));
    }
}
