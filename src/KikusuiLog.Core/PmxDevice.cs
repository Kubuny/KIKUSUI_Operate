using System.Globalization;

namespace KikusuiLog.Core;

public sealed class PmxDevice
{
    /// <summary>PMX18-5A の定格上限。</summary>
    public const double MaxVoltage = 18.0;
    public const double MaxCurrent = 5.0;

    private readonly IScpiTransport _transport;
    private bool _compoundQueryChecked;

    public PmxDevice(IScpiTransport transport)
    {
        _transport = transport;
    }

    public bool UseCompoundQuery { get; private set; }

    public async Task<string> IdentifyAsync(CancellationToken ct)
    {
        var idn = await _transport.QueryAsync("*IDN?", ct).ConfigureAwait(false);
        return idn.Trim();
    }

    public async Task InitializeAsync(CancellationToken ct)
    {
        if (_compoundQueryChecked) return;
        _compoundQueryChecked = true;

        try
        {
            var resp = await _transport.QueryAsync("MEAS:VOLT?;:MEAS:CURR?", ct).ConfigureAwait(false);
            var values = ScpiResponseParser.ParseNr3List(resp);
            UseCompoundQuery = values.Length == 2;
        }
        catch (Exception ex) when (ex is PmxProtocolException or PmxIoException)
        {
            UseCompoundQuery = false;
        }
    }

    public async Task<(double Voltage, double Current)> ReadMeasurementAsync(CancellationToken ct)
    {
        if (!_compoundQueryChecked)
        {
            await InitializeAsync(ct).ConfigureAwait(false);
        }

        if (UseCompoundQuery)
        {
            try
            {
                var resp = await _transport.QueryAsync("MEAS:VOLT?;:MEAS:CURR?", ct).ConfigureAwait(false);
                var values = ScpiResponseParser.ParseNr3List(resp);
                if (values.Length == 2)
                {
                    return (values[0], values[1]);
                }
            }
            catch (PmxProtocolException)
            {
                // 想定外の応答。以後は個別問い合わせにフォールバックする。
            }
            UseCompoundQuery = false;
        }

        var v = ScpiResponseParser.ParseNr3(await _transport.QueryAsync("MEAS:VOLT?", ct).ConfigureAwait(false));
        var i = ScpiResponseParser.ParseNr3(await _transport.QueryAsync("MEAS:CURR?", ct).ConfigureAwait(false));
        return (v, i);
    }

    public async Task<DeviceStatus> ReadStatusAsync(CancellationToken ct)
    {
        var oper = ScpiResponseParser.ParseNr1(await _transport.QueryAsync("STAT:OPER:COND?", ct).ConfigureAwait(false));
        var ques = ScpiResponseParser.ParseNr1(await _transport.QueryAsync("STAT:QUES:COND?", ct).ConfigureAwait(false));
        return new DeviceStatus(oper, ques);
    }

    /// <summary>現在の設定電圧・設定電流を読み出す。</summary>
    public async Task<(double Voltage, double Current)> ReadSettingsAsync(CancellationToken ct)
    {
        var v = ScpiResponseParser.ParseNr3(await _transport.QueryAsync("VOLT?", ct).ConfigureAwait(false));
        var i = ScpiResponseParser.ParseNr3(await _transport.QueryAsync("CURR?", ct).ConfigureAwait(false));
        return (v, i);
    }

    /// <summary>出力電圧を設定する（0〜<see cref="MaxVoltage"/> V にクランプ）。</summary>
    public Task SetVoltageAsync(double volts, CancellationToken ct)
    {
        var clamped = Math.Clamp(volts, 0, MaxVoltage);
        return _transport.WriteAsync($"VOLT {clamped.ToString("0.000", CultureInfo.InvariantCulture)}", ct);
    }

    /// <summary>出力電流を設定する（0〜<see cref="MaxCurrent"/> A にクランプ）。</summary>
    public Task SetCurrentAsync(double amps, CancellationToken ct)
    {
        var clamped = Math.Clamp(amps, 0, MaxCurrent);
        return _transport.WriteAsync($"CURR {clamped.ToString("0.0000", CultureInfo.InvariantCulture)}", ct);
    }

    /// <summary>出力の ON/OFF を切り替える。</summary>
    public Task SetOutputAsync(bool on, CancellationToken ct) =>
        _transport.WriteAsync(on ? "OUTP ON" : "OUTP OFF", ct);
}
