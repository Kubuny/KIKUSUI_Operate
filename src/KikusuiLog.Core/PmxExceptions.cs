namespace KikusuiLog.Core;

public class PmxIoException : Exception
{
    public PmxIoException(string message) : base(message) { }
    public PmxIoException(string message, Exception inner) : base(message, inner) { }
}

public class PmxProtocolException : Exception
{
    public string RawResponse { get; }

    public PmxProtocolException(string message, string rawResponse) : base(message)
    {
        RawResponse = rawResponse;
    }
}
