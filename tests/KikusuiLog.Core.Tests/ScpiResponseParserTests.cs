using System.Globalization;
using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class ScpiResponseParserTests
{
    [Theory]
    [InlineData("1.2345E+01", 12.345)]
    [InlineData("0.0000E+00", 0.0)]
    [InlineData("-3.5000E+00", -3.5)]
    [InlineData("1.2345E+01\r\n", 12.345)]
    [InlineData("  1.2345E+01  ", 12.345)]
    public void ParseNr3_ParsesValidResponses(string input, double expected)
    {
        Assert.Equal(expected, ScpiResponseParser.ParseNr3(input), precision: 6);
    }

    [Fact]
    public void ParseNr3_ThrowsOnInvalidInput()
    {
        Assert.Throws<PmxProtocolException>(() => ScpiResponseParser.ParseNr3("not-a-number"));
    }

    [Theory]
    [InlineData("ja-JP")]
    [InlineData("de-DE")]
    public void ParseNr3_IsCultureInvariant(string cultureName)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var value = ScpiResponseParser.ParseNr3("1.2345E+01");
            Assert.Equal(12.345, value, precision: 6);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void ParseNr1_ParsesInteger()
    {
        Assert.Equal(768, ScpiResponseParser.ParseNr1("768"));
        Assert.Equal(768, ScpiResponseParser.ParseNr1(" 768 \r\n"));
    }

    [Fact]
    public void ParseNr1_ThrowsOnInvalidInput()
    {
        Assert.Throws<PmxProtocolException>(() => ScpiResponseParser.ParseNr1("abc"));
    }

    [Fact]
    public void ParseNr3List_SplitsBySemicolon()
    {
        var values = ScpiResponseParser.ParseNr3List("1.0E+01;2.0E+00");
        Assert.Equal(new[] { 10.0, 2.0 }, values);
    }

    [Fact]
    public void ParseNr3List_ThrowsOnInvalidInput()
    {
        Assert.Throws<PmxProtocolException>(() => ScpiResponseParser.ParseNr3List("1.0E+01;bad"));
    }
}
