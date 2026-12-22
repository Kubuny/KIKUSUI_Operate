using System.Globalization;

namespace KikusuiLog.Core;

public sealed class SimulatedTransport : IScpiTransport
{
    private const string IdnResponse = "KIKUSUI,PMX18-5A,SIM00000,SIMULATED";

    private readonly Random _rng = new(12345);
    private int _tick;
    private bool _connected;
    private readonly State _state;

    /// <summary>複数の接続(確認用・記録用)で共有できる、模擬機器の設定状態。</summary>
    public sealed class State
    {
        public double SetVoltage = 12.0;
        public double SetCurrent = 2.0;
        public bool OutputOn = true;
    }

    public SimulatedTransport(State? state = null)
    {
        _state = state ?? new State();
    }

    public bool IsConnected => _connected;

    public Task ConnectAsync(CancellationToken ct)
    {
        _connected = true;
        return Task.CompletedTask;
    }

    public Task<string> QueryAsync(string command, CancellationToken ct)
    {
        if (!_connected)
        {
            throw new PmxIoException("機器に接続されていません。");
        }

        var trimmed = command.Trim();
        var response = trimmed switch
        {
            "*IDN?" => IdnResponse,
            "MEAS:VOLT?" or "MEASure:SCALar:VOLTage:DC?" => FormatNr3(NextVoltage()),
            "MEAS:CURR?" or "MEASure:SCALar:CURRent:DC?" => FormatNr3(NextCurrent()),
            "VOLT?" => FormatNr3(_state.SetVoltage),
            "CURR?" => FormatNr3(_state.SetCurrent),
            "STAT:OPER:COND?" => _state.OutputOn ? "768" : "256",
            "STAT:QUES:COND?" => "0",
            _ => FormatNr3(0.0),
        };
        return Task.FromResult(response);
    }

    public Task WriteAsync(string command, CancellationToken ct)
    {
        if (!_connected)
        {
            throw new PmxIoException("機器に接続されていません。");
        }

        var trimmed = command.Trim();
        if (trimmed.StartsWith("VOLT ", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(trimmed[5..], NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
        {
            _state.SetVoltage = v;
        }
        else if (trimmed.StartsWith("CURR ", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(trimmed[5..], NumberStyles.Float, CultureInfo.InvariantCulture, out var i))
        {
            _state.SetCurrent = i;
        }
        else if (trimmed.Equals("OUTP ON", StringComparison.OrdinalIgnoreCase))
        {
            _state.OutputOn = true;
        }
        else if (trimmed.Equals("OUTP OFF", StringComparison.OrdinalIgnoreCase))
        {
            _state.OutputOn = false;
        }
        return Task.CompletedTask;
    }

    private double NextVoltage()
    {
        _tick++;
        var t = _tick * 0.1;
        var noise = (_rng.NextDouble() - 0.5) * 0.02;
        if (!_state.OutputOn) return 0.0;
        return _state.SetVoltage + 0.02 * Math.Sin(t) + noise;
    }

    private double NextCurrent()
    {
        _tick++;
        var t = _tick * 0.1;
        var noise = (_rng.NextDouble() - 0.5) * 0.01;
        if (!_state.OutputOn) return 0.0;
        return _state.SetCurrent + 0.01 * Math.Sin(t * 0.7) + noise;
    }

    private static string FormatNr3(double value) =>
        value.ToString("0.0000E+00", CultureInfo.InvariantCulture);

    public Task DisconnectAsync()
    {
        _connected = false;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        _connected = false;
        return ValueTask.CompletedTask;
    }
}
