namespace KikusuiLog.Core;

public readonly record struct Sample(
    DateTimeOffset Timestamp,
    double ElapsedSeconds,
    double Voltage,
    double Current,
    DeviceStatus Status,
    double EnergyJoules = 0,
    string Marker = "")
{
    public double Power => Voltage * Current;

    public double EnergyWattHours => EnergyJoules / 3600.0;
}
