using Sanet.Cocodif.Services;
using Shouldly;
using Xunit;

namespace Sanet.Cocodif.Tests.Services;

public class UnifiedDiffParserTests
{
    [Fact]
    public void Parse_EmptyDiff_ReturnsEmptyMap()
    {
        UnifiedDiffParser.Parse("").ShouldBeEmpty();
    }

    [Fact]
    public void Parse_ExtractsAddedLinesFromHunks()
    {
        const string diff = """
            diff --git a/src/A.cs b/src/A.cs
            index 1111111..2222222 100644
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -10,3 +10,4 @@ namespace Foo
             context
            -old
            +new1
            +new2
             context
            @@ -30,0 +33,2 @@
            +added
            +added2
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/A.cs"]);
        result["src/A.cs"].ShouldBe([11, 12, 33, 34]);
    }

    [Fact]
    public void Parse_NewFile_IncludesAllAddedLines()
    {
        const string diff = """
            diff --git a/src/New.cs b/src/New.cs
            new file mode 100644
            index 0000000..1111111
            --- /dev/null
            +++ b/src/New.cs
            @@ -0,0 +1,3 @@
            +line one
            +line two
            +line three
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result["src/New.cs"].ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void Parse_DeletedFile_IsIgnored()
    {
        const string diff = """
            diff --git a/src/Deleted.cs b/src/Deleted.cs
            deleted file mode 100644
            --- a/src/Deleted.cs
            +++ /dev/null
            @@ -1,2 +0,0 @@
            -a
            -b
            """;

        UnifiedDiffParser.Parse(diff).ShouldBeEmpty();
    }

    [Fact]
    public void Parse_MultipleFiles_SeparatesChangedLines()
    {
        const string diff = """
            diff --git a/src/A.cs b/src/A.cs
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -1,0 +2,1 @@
            +a
            diff --git a/src/B.cs b/src/B.cs
            --- a/src/B.cs
            +++ b/src/B.cs
            @@ -5,0 +6,2 @@
            +b1
            +b2
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result.Count.ShouldBe(2);
        result["src/A.cs"].ShouldBe([2]);
        result["src/B.cs"].ShouldBe([6, 7]);
    }

    [Fact]
    public void Parse_RenamedFile_UsesNewPath()
    {
        const string diff = """
            diff --git a/src/Old.cs b/src/New.cs
            similarity index 90%
            rename from src/Old.cs
            rename to src/New.cs
            --- a/src/Old.cs
            +++ b/src/New.cs
            @@ -1,0 +2,1 @@
            +changed
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/New.cs"]);
        result["src/New.cs"].ShouldBe([2]);
    }

    [Fact]
    public void Parse_QuotedPathWithTab_IsUnescaped()
    {
        const string diff = "diff --git \"a/src/With\\tTab.cs\" \"b/src/With\\tTab.cs\"\n" +
                            "--- \"a/src/With\\tTab.cs\"\n" +
                            "+++ \"b/src/With\\tTab.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/With\tTab.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathWithUtf8Octal_IsDecoded()
    {
        const string diff = "--- \"a/src/\\303\\251.cs\"\n" +
                            "+++ \"b/src/\\303\\251.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/é.cs"]);
    }

    [Fact]
    public void Parse_AddedLineBeginningWithPlus_IsNotTreatedAsHeader()
    {
        const string diff = """
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -1,0 +2,1 @@
            ++++ not a header
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result["src/A.cs"].ShouldBe([2]);
    }

    [Fact]
    public void Parse_NoNewlineMarker_IsIgnored()
    {
        const string diff = "--- a/src/A.cs\n" +
                            "+++ b/src/A.cs\n" +
                            "@@ -1,1 +1,1 @@\n" +
                            "-old\n" +
                            "+new\n" +
                            "\\ No newline at end of file\n";

        var result = UnifiedDiffParser.Parse(diff);

        result["src/A.cs"].ShouldBe([1]);
    }

    [Fact]
    public void Parse_ContextLinesDoNotCountAsAddedLines()
    {
        const string diff = """
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -10,3 +10,3 @@
             context one
            +changed
             context two
            """;

        var result = UnifiedDiffParser.Parse(diff);

        // Context starts at 10, the added line is the second new-side line.
        result["src/A.cs"].ShouldBe([11]);
    }
}
