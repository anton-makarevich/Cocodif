using Sanet.Cocodif.Services;
using Shouldly;
using Xunit;

namespace Sanet.Cocodif.Tests.Services;

public class PathNormalizerTests
{
    [Fact]
    public void Normalize_AbsolutePath_ReturnsRelative()
    {
        var normalizer = new PathNormalizer("/home/user/repo");
        var result = normalizer.Normalize("/home/user/repo/src/Program.cs");
        result.ShouldBe("src/Program.cs");
    }

    [Fact]
    public void Normalize_DifferentCase_HandlesCorrectly()
    {
        var normalizer = new PathNormalizer("/home/user/Repo");
        var result = normalizer.Normalize("/home/user/repo/src/Program.cs");
        result.ShouldBe("src/Program.cs");
    }

    [Fact]
    public void Normalize_FileOutsideRoot_ReturnsFileName()
    {
        var normalizer = new PathNormalizer("/home/user/repo");
        var result = normalizer.Normalize("/tmp/some-other/file.cs");
        result.ShouldBe("file.cs");
    }

    [Fact]
    public void Normalize_AlternateRootSpelling_ReturnsSameRelativePath()
    {
        // /home/user/link is a symlink to /home/user/physical.
        var normalizer = new PathNormalizer("/home/user/link", "/home/user/physical");

        normalizer.Normalize("/home/user/link/sub/Program.cs").ShouldBe("sub/Program.cs");
        normalizer.Normalize("/home/user/physical/sub/Program.cs").ShouldBe("sub/Program.cs");
    }

    [Fact]
    public void Normalize_FilesystemRoot_ReturnsPathWithoutLeadingSeparator()
    {
        var normalizer = new PathNormalizer("/");
        var result = normalizer.Normalize("/etc/hosts");
        result.ShouldBe("etc/hosts");
    }

    [Fact]
    public void Normalize_SiblingWithSharedPrefix_IsNotTreatedAsInsideRoot()
    {
        var normalizer = new PathNormalizer("/home/user/repo");
        var result = normalizer.Normalize("/home/user/repo-other/file.cs");
        result.ShouldBe("file.cs");
    }

    [Fact]
    public void TryNormalize_SiblingWithSharedPrefix_ReturnsFalse()
    {
        var normalizer = new PathNormalizer("/home/user/repo", "/home/user/physical");

        normalizer.TryNormalize("/home/user/repo-other/file.cs", out _).ShouldBeFalse();
        normalizer.TryNormalize("/home/user/physical/file.cs", out var relative).ShouldBeTrue();
        relative.ShouldBe("file.cs");
    }
}
