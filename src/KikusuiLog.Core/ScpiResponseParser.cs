using System.Globalization;

namespace KikusuiLog.Core;

public static class ScpiResponseParser
{
    public static double ParseNr3(string response)
    {
        var trimmed = response.Trim();
        if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            throw new PmxProtocolException($"数値として解釈できない応答です: \"{trimmed}\"", response);
        }
        return value;
    }

    public static int ParseNr1(string response)
    {
        var trimmed = response.Trim();
        if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            throw new PmxProtocolException($"整数として解釈できない応答です: \"{trimmed}\"", response);
        }
        return value;
    }

    public static double[] ParseNr3List(string response)
    {
        var trimmed = response.Trim();
        var parts = trimmed.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            throw new PmxProtocolException($"数値リストとして解釈できない応答です: \"{trimmed}\"", response);
        }

        var result = new double[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out result[i]))
            {
                throw new PmxProtocolException($"数値リストとして解釈できない応答です: \"{trimmed}\"", response);
            }
        }
        return result;
    }
}
