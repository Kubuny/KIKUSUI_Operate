namespace KikusuiLog.Core;

public readonly record struct Sample(
    DateTimeOffset Timestamp,
    double ElapsedSeconds,
    double Voltage,
    double Current,
    DeviceStatus Status)
{
    public double Power => Voltage * Current;
}
