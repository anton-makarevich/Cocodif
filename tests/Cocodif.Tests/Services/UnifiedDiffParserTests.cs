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
    public void Parse_NoNewlineMarkerInsideHunk_IsSkipped()
    {
        const string diff = "--- a/src/A.cs\n" +
                            "+++ b/src/A.cs\n" +
                            "@@ -1,2 +1,2 @@\n" +
                            "-old\n" +
                            "\\ No newline at end of file\n" +
                            "+new\n" +
                            "+another\n" +
                            "\\ No newline at end of file\n";

        var result = UnifiedDiffParser.Parse(diff);

        result["src/A.cs"].ShouldBe([1, 2]);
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

    [Fact]
    public void Parse_HunkHeaderWithoutCounts_DefaultsToOneLine()
    {
        const string diff = """
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -4 +4 @@
            -old
            +new
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result["src/A.cs"].ShouldBe([4]);
    }

    [Fact]
    public void Parse_PathWithTabTimestamp_IsTrimmed()
    {
        const string diff = "--- a/src/A.cs\t2024-01-01 00:00:00\n" +
                            "+++ b/src/A.cs\t2024-01-01 00:00:00\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/A.cs"]);
    }

    [Fact]
    public void Parse_UnquotedPathWithTrailingSpace_IsPreserved()
    {
        const string diff = "--- a/src/A.cs \n" +
                            "+++ b/src/A.cs \n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/A.cs "]);
    }

    [Fact]
    public void Parse_WindowsStylePath_IsNormalized()
    {
        const string diff = """
            --- a/src\Sub\A.cs
            +++ b/src\Sub\A.cs
            @@ -1,0 +2,1 @@
            +changed
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/Sub/A.cs"]);
    }

    [Fact]
    public void Parse_DotSlashAndLeadingSlashPaths_AreNormalized()
    {
        const string diff = """
            --- a/./src/A.cs
            +++ b/./src/A.cs
            @@ -1,0 +2,1 @@
            +a
            --- a//src/B.cs
            +++ b//src/B.cs
            @@ -1,0 +2,1 @@
            +b
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result.ShouldContainKey("src/A.cs");
        result.ShouldContainKey("src/B.cs");
    }

    [Fact]
    public void Parse_QuotedPathWithEscapedQuote_IsUnescaped()
    {
        const string diff = "--- \"a/src/With\\\"Quote.cs\"\n" +
                            "+++ \"b/src/With\\\"Quote.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/With\"Quote.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathWithEscapedBackslash_IsNormalized()
    {
        const string diff = "--- \"a/src/Back\\\\Slash.cs\"\n" +
                            "+++ \"b/src/Back\\\\Slash.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        // The unescaped backslash is treated as a path separator.
        result.Keys.ShouldBe(["src/Back/Slash.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathEndingWithEscapedBackslash_DetectsClosingQuote()
    {
        // The name ends with a literal backslash, which Git emits as "\\" before
        // the closing quote.
        const string diff = "--- \"a/src/Dir\\\\\"\n" +
                            "+++ \"b/src/Dir\\\\\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/Dir/"]);
    }

    [Fact]
    public void Parse_QuotedPathWithSupplementaryUnicode_IsDecoded()
    {
        const string diff = "--- \"a/src/😀.cs\"\n" +
                            "+++ \"b/src/😀.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/😀.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathWithControlCharacters_IsUnescaped()
    {
        const string diff = "--- \"a/src/Line\\nBreak.cs\"\n" +
                            "+++ \"b/src/Line\\nBreak.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/Line\nBreak.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathWithCarriageReturn_IsUnescaped()
    {
        const string diff = "--- \"a/src/Line\\rBreak.cs\"\n" +
                            "+++ \"b/src/Line\\rBreak.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/Line\rBreak.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathWithControlEscapes_IsUnescaped()
    {
        // Git escapes BEL, backspace, form feed and vertical tab as \a, \b, \f, \v.
        const string diff = "--- \"a/src/Ctrl\\a\\b\\f\\v.cs\"\n" +
                            "+++ \"b/src/Ctrl\\a\\b\\f\\v.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/Ctrl\a\b\f\v.cs"]);
    }

    [Fact]
    public void Parse_QuotedPathWithUnknownEscape_KeepsFollowingCharacter()
    {
        const string diff = "--- \"a/src/Caf\\q.cs\"\n" +
                            "+++ \"b/src/Caf\\q.cs\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldBe(["src/Cafq.cs"]);
    }

    [Fact]
    public void Parse_UnterminatedQuotedPath_DoesNotThrow()
    {
        const string diff = "--- \"a/src/Broken.cs\n" +
                            "+++ \"b/src/Broken.cs\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldHaveSingleItem().ShouldContain("Broken.cs");
    }

    [Fact]
    public void Parse_QuotedPathWithOnlyEscapedClosingQuote_IsNotTreatedAsTerminated()
    {
        // The trailing quote is escaped, so there is no real closing quote. The
        // parser must not mistake it for the end of the path.
        const string diff = "--- \"a/src/Escaped\\\"\n" +
                            "+++ \"b/src/Escaped\\\"\n" +
                            "@@ -1,0 +2,1 @@\n" +
                            "+changed\n";

        var result = UnifiedDiffParser.Parse(diff);

        result.Keys.ShouldHaveSingleItem().ShouldContain("Escaped");
    }

    [Fact]
    public void Parse_MalformedHunkHeader_IsIgnored()
    {
        const string diff = """
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ this is not a hunk header @@
            +not a changed line
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result.ShouldContainKey("src/A.cs");
        result["src/A.cs"].ShouldBeEmpty();
    }

    [Fact]
    public void Parse_HunkEndsAtBlankLine_AndParsingResumes()
    {
        const string diff = """
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -1,3 +1,3 @@
            +one

            +++ b/src/B.cs
            @@ -1,0 +2,1 @@
            +b
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result["src/A.cs"].ShouldBe([1]);
        result["src/B.cs"].ShouldBe([2]);
    }

    [Fact]
    public void Parse_UnexpectedLineEndsHunk_AndParsingResumes()
    {
        const string diff = """
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -1,5 +1,5 @@
            +one
            diff --git a/src/B.cs b/src/B.cs
            --- a/src/B.cs
            +++ b/src/B.cs
            @@ -5,0 +6,2 @@
            +b1
            +b2
            """;

        var result = UnifiedDiffParser.Parse(diff);

        result["src/A.cs"].ShouldBe([1]);
        result["src/B.cs"].ShouldBe([6, 7]);
    }
}
