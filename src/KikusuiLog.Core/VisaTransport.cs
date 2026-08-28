using System.Runtime.InteropServices;
using System.Text;

namespace KikusuiLog.Core;

/// <summary>
/// NI-VISA / Keysight IO Libraries など、システムにインストール済みの VISA ランタイム
/// (visa64.dll) を P/Invoke で呼び出す USB(USBTMC) 用トランスポート。
/// VISA が未インストールの環境では ConnectAsync が PmxIoException を投げる。
/// </summary>
public sealed class VisaTransport : IScpiTransport
{
    private const int VI_SUCCESS = 0;
    private const int VI_ATTR_TMO_VALUE = 0x3FFF001A;
    private const int VI_TIMEOUT_MS = 3000;

    private readonly string _resource;
    private int _resourceManager;
    private int _session;

    public VisaTransport(string resource)
    {
        _resource = resource;
    }

    public bool IsConnected { get; private set; }

    public Task ConnectAsync(CancellationToken ct)
    {
        return Task.Run(() =>
        {
            int rmStatus;
            try
            {
                rmStatus = viOpenDefaultRM(out _resourceManager);
            }
            catch (DllNotFoundException ex)
            {
                throw new PmxIoException(
                    "VISA ランタイムが見つかりません。NI-VISA または Keysight IO Libraries などをインストールしてください。", ex);
            }
            catch (BadImageFormatException ex)
            {
                throw new PmxIoException("VISA ランタイムのビット数が一致しません（64bit 版が必要です）。", ex);
            }

            if (rmStatus < VI_SUCCESS)
            {
                throw new PmxIoException($"VISA リソースマネージャを開けません (0x{unchecked((uint)rmStatus):X8})。");
            }

            var openStatus = viOpen(_resourceManager, _resource, 0, VI_TIMEOUT_MS, out _session);
            if (openStatus < VI_SUCCESS)
            {
                viClose(_resourceManager);
                throw new PmxIoException(
                    $"USB 機器 \"{_resource}\" に接続できません (0x{unchecked((uint)openStatus):X8})。USB ケーブルの接続を確認してください。");
            }

            viSetAttribute(_session, VI_ATTR_TMO_VALUE, VI_TIMEOUT_MS);
            IsConnected = true;
        }, ct);
    }

    public Task<string> QueryAsync(string command, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            if (!IsConnected)
            {
                throw new PmxIoException("機器に接続されていません。");
            }

            var payload = Encoding.ASCII.GetBytes(command + "\n");
            var writeStatus = viWrite(_session, payload, payload.Length, out _);
            if (writeStatus < VI_SUCCESS)
            {
                throw new PmxIoException($"USB 機器への送信に失敗しました (0x{unchecked((uint)writeStatus):X8})。");
            }

            var buffer = new byte[1024];
            var readStatus = viRead(_session, buffer, buffer.Length, out var readCount);
            if (readStatus < VI_SUCCESS)
            {
                throw new PmxIoException($"USB 機器からの応答がありません (0x{unchecked((uint)readStatus):X8})。");
            }

            return Encoding.ASCII.GetString(buffer, 0, readCount).TrimEnd('\r', '\n');
        }, ct);
    }

    public Task WriteAsync(string command, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            if (!IsConnected)
            {
                throw new PmxIoException("機器に接続されていません。");
            }

            var payload = Encoding.ASCII.GetBytes(command + "\n");
            var writeStatus = viWrite(_session, payload, payload.Length, out _);
            if (writeStatus < VI_SUCCESS)
            {
                throw new PmxIoException($"USB 機器への送信に失敗しました (0x{unchecked((uint)writeStatus):X8})。");
            }
        }, ct);
    }

    public Task DisconnectAsync()
    {
        if (_session != 0)
        {
            // USB(USBTMC-USB488) はセッションを開くと自動でリモート状態になり本体パネルが
            // ロックされる。切断時に SYST:LOC を送ってパネル操作を即座に返却する（ベストエフォート）。
            try
            {
                var payload = Encoding.ASCII.GetBytes("SYST:LOC\n");
                viWrite(_session, payload, payload.Length, out _);
            }
            catch
            {
                // 既に機器が外れている等で失敗しても切断処理は継続する。
            }

            viClose(_session);
            _session = 0;
        }
        if (_resourceManager != 0)
        {
            viClose(_resourceManager);
            _resourceManager = 0;
        }
        IsConnected = false;
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
    }

    /// <summary>接続されている USBTMC 機器の VISA リソース文字列一覧を取得する。VISA 未インストール時は空配列。</summary>
    public static string[] FindUsbResources()
    {
        try
        {
            var rmStatus = viOpenDefaultRM(out var rm);
            if (rmStatus < VI_SUCCESS)
            {
                return Array.Empty<string>();
            }

            try
            {
                var desc = new StringBuilder(257);
                var findStatus = viFindRsrc(rm, "USB?*INSTR", out var findList, out var count, desc);
                if (findStatus < VI_SUCCESS || count == 0)
                {
                    return Array.Empty<string>();
                }

                var results = new List<string> { desc.ToString() };
                for (var i = 1; i < count; i++)
                {
                    var next = new StringBuilder(257);
                    if (viFindNext(findList, next) < VI_SUCCESS)
                    {
                        break;
                    }
                    results.Add(next.ToString());
                }
                viClose(findList);
                return results.ToArray();
            }
            finally
            {
                viClose(rm);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException)
        {
            return Array.Empty<string>();
        }
    }

    [DllImport("visa64.dll")]
    private static extern int viOpenDefaultRM(out int sesn);

    [DllImport("visa64.dll")]
    private static extern int viFindRsrc(int sesn, string expr, out int vi, out int retCnt, StringBuilder desc);

    [DllImport("visa64.dll")]
    private static extern int viFindNext(int vi, StringBuilder desc);

    [DllImport("visa64.dll")]
    private static extern int viOpen(int sesn, string viDesc, int mode, int timeout, out int vi);

    [DllImport("visa64.dll")]
    private static extern int viSetAttribute(int vi, int attribute, int attrValue);

    [DllImport("visa64.dll")]
    private static extern int viWrite(int vi, byte[] buf, int cnt, out int retCnt);

    [DllImport("visa64.dll")]
    private static extern int viRead(int vi, byte[] buf, int cnt, out int retCnt);

    [DllImport("visa64.dll")]
    private static extern int viClose(int vi);
}
