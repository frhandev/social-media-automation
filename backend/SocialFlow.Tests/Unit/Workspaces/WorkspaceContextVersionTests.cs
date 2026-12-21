using SocialFlow.Application.Workspaces;

namespace SocialFlow.Tests.Unit.Workspaces;

public sealed class WorkspaceContextVersionTests
{
    [Theory]
    [InlineData("0", 0L)]
    [InlineData("1", 1L)]
    [InlineData("0042", 42L)]
    [InlineData("2147483648", 2147483648L)]
    [InlineData("9007199254740991", WorkspaceContextVersion.MaxValue)]
    public void Parse_AcceptsValidVersion(string raw, long expected)
    {
        var status = WorkspaceContextVersion.Parse(
            new[] { raw }, out var version);

        Assert.Equal(WorkspaceContextVersionStatus.Valid, status);
        Assert.Equal(expected, version);
    }

    [Fact]
    public void Parse_DistinguishesAbsentHeader()
    {
        var status = WorkspaceContextVersion.Parse(null, out var version);

        Assert.Equal(WorkspaceContextVersionStatus.Missing, status);
        Assert.Equal(0L, version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1.0")]
    [InlineData("1e3")]
    [InlineData("abc")]
    [InlineData(" 1")]
    [InlineData("1 ")]
    [InlineData("1,2")]
    [InlineData("1,1")]
    [InlineData("1\0")]
    [InlineData("١")]
    [InlineData("9007199254740992")]
    [InlineData("9223372036854775807")]
    [InlineData("9223372036854775808")]
    public void Parse_RejectsInvalidValue(string? raw)
    {
        var status = WorkspaceContextVersion.Parse(
            new string?[] { raw }, out var version);

        Assert.Equal(WorkspaceContextVersionStatus.Invalid, status);
        Assert.Equal(0L, version);
    }

    [Fact]
    public void Parse_RejectsPresentHeaderWithoutValues()
    {
        var status = WorkspaceContextVersion.Parse(
            Array.Empty<string>(), out var version);

        Assert.Equal(WorkspaceContextVersionStatus.Invalid, status);
        Assert.Equal(0L, version);
    }

    [Theory]
    [InlineData("1", "1")]
    [InlineData("1", "2")]
    [InlineData("", "1")]
    public void Parse_RejectsMultipleHeaderValues(string first, string second)
    {
        var status = WorkspaceContextVersion.Parse(
            new[] { first, second }, out var version);

        Assert.Equal(WorkspaceContextVersionStatus.Invalid, status);
        Assert.Equal(0L, version);
    }

    [Theory]
    [InlineData(-1L, false)]
    [InlineData(0L, true)]
    [InlineData(1L, true)]
    [InlineData(WorkspaceContextVersion.MaxValue, true)]
    [InlineData(WorkspaceContextVersion.MaxValue + 1L, false)]
    [InlineData(long.MaxValue, false)]
    public void IsValid_ChecksSafeIntegerRange(long version, bool expected)
    {
        Assert.Equal(expected, WorkspaceContextVersion.IsValid(version));
    }
}
