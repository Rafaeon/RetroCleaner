using RetroCleaner.Core.Utilities;

public class BytesFormatterTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1, "1 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1_048_576, "1.0 MB")]
    [InlineData(1_073_741_824, "1.0 GB")]
    [InlineData(1_099_511_627_776, "1.0 TB")]
    public void Format_ReturnsExpectedString(long bytes, string expected)
    {
        Assert.Equal(expected, BytesFormatter.Format(bytes));
    }
}
