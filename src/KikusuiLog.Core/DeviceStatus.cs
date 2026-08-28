namespace KikusuiLog.Core;

public readonly record struct DeviceStatus(int OperCondition, int QuesCondition)
{
    public static readonly DeviceStatus Unknown = new(-1, -1);

    public bool IsKnown => OperCondition >= 0 && QuesCondition >= 0;

    public bool IsCv => (OperCondition & 0x0100) != 0;
    public bool IsOutputOn => (OperCondition & 0x0200) != 0;
    public bool IsCc => (OperCondition & 0x0400) != 0;

    public bool Ovp => (QuesCondition & 0x0001) != 0;
    public bool Ocp => (QuesCondition & 0x0002) != 0;
    public bool AcFail => (QuesCondition & 0x0004) != 0;
    public bool OverTemp => (QuesCondition & 0x0010) != 0;

    public string ModeText => !IsKnown ? "--" : IsCc ? "CC" : IsCv ? "CV" : "--";

    public string OutputText => !IsKnown ? "--" : IsOutputOn ? "ON" : "OFF";

    public string AlarmText
    {
        get
        {
            if (!IsKnown) return string.Empty;
            var flags = new List<string>();
            if (Ovp) flags.Add("OVP");
            if (Ocp) flags.Add("OCP");
            if (AcFail) flags.Add("ACFAIL");
            if (OverTemp) flags.Add("OT");
            return string.Join("|", flags);
        }
    }

    public bool HasAlarm => !string.IsNullOrEmpty(AlarmText);
}
