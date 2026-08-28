namespace KikusuiLog.App;

public sealed class ConnectionHelpForm : Form
{
    private const string HelpText =
        "1. LAN ケーブルを PMX 背面の RJ-45 に挿す（ハブ/ルータ経由。直結ならクロス不要・AUTO MDIX 対応）\r\n\r\n" +
        "2. 本体の CONFIG キーを押し、CF20 を \"LAn\" に、CF30(DHCP)=on、CF31(AUTO IP)=on にする\r\n\r\n" +
        "3. LOCAL キーで設定モードを抜け、本体を再起動する\r\n\r\n" +
        "4. CONFIG キーで CF35 / CF36 / CF37 / CF38 を表示 → IP アドレスの 1〜4 番目の数値\r\n" +
        "   例: 192 / 168 / 0 / 10 → 192.168.0.10\r\n\r\n" +
        "5. ブラウザで http://<そのIP> が開ければ通信できています\r\n\r\n" +
        "6. このソフトの「IPアドレス」欄にその値を入れて［接続］";

    public ConnectionHelpForm()
    {
        Text = "接続のしかた";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(480, 380);

        var textBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = SystemColors.Control,
            Text = HelpText,
            Font = new Font("Segoe UI", 9.5f),
        };

        var okButton = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Dock = DockStyle.Bottom,
            Height = 32,
        };

        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
        panel.Controls.Add(textBox);

        Controls.Add(panel);
        Controls.Add(okButton);
        AcceptButton = okButton;
    }
}
