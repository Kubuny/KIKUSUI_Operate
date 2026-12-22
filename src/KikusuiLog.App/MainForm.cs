using System.Diagnostics;
using KikusuiLog.Core;

namespace KikusuiLog.App;

public sealed class MainForm : Form
{
    private enum UiState { Disconnected, Connecting, Connected, Recording, Reconnecting }

    // --- 接続 ---
    private RadioButton _rbLan = null!;
    private RadioButton _rbUsb = null!;
    private TableLayoutPanel _lanRow = null!;
    private TableLayoutPanel _usbRow = null!;
    private TextBox _txtHost = null!;
    private NumericUpDown _numPort = null!;
    private ComboBox _cmbUsbDevice = null!;
    private Button _btnUsbRefresh = null!;
    private Button _btnConnect = null!;
    private Button _btnDisconnect = null!;
    private Label _lblConnDot = null!;
    private Label _lblConnStatus = null!;
    private Label _lblDeviceInfo = null!;
    private CheckBox _chkDemoMode = null!;

    private bool IsUsbMode => _rbUsb.Checked;

    // --- ログ設定 ---
    private TextBox _txtOutputFolder = null!;
    private Button _btnBrowse = null!;
    private CheckBox _chkAutoMode = null!;
    private Label _lblFilePreview = null!;
    private ComboBox _cmbInterval = null!;
    private CheckBox _chkMetaComments = null!;
    private CheckBox _chkAutoReconnect = null!;

    // --- 数値表示 ---
    private Label _lblVoltage = null!;
    private Label _lblCurrent = null!;
    private Label _lblPower = null!;
    private Label _lblMode = null!;
    private Label _lblOutput = null!;
    private Label _lblAlarm = null!;

    // --- 出力設定（電圧・電流のみ） ---
    private NumericUpDown _numVoltageSet = null!;
    private Button _btnSetVoltage = null!;
    private NumericUpDown _numCurrentSet = null!;
    private Button _btnSetCurrent = null!;
    private Button _btnOutputOn = null!;
    private Button _btnOutputOff = null!;

    // --- グラフ ---
    private ComboBox _cmbChartWindow = null!;
    private CheckBox _chkShowVoltage = null!;
    private CheckBox _chkShowCurrent = null!;
    private StripChartControl _chart = null!;

    // --- 操作 ---
    private Button _btnStart = null!;
    private Button _btnStop = null!;
    private Button _btnOpenFolder = null!;
    private ComboBox _cmbMarker = null!;
    private Button _btnMarker = null!;

    // --- イベント ---
    private ListBox _lstEvents = null!;

    // --- ステータスバー ---
    private ToolStripStatusLabel _statusRecDot = null!;
    private ToolStripStatusLabel _statusElapsed = null!;
    private ToolStripStatusLabel _statusRows = null!;
    private ToolStripStatusLabel _statusErrors = null!;
    private ToolStripStatusLabel _statusFile = null!;

    private ToolStripMenuItem _menuShowVoltage = null!;
    private ToolStripMenuItem _menuShowCurrent = null!;

    private readonly System.Windows.Forms.Timer _uiTimer;
    private readonly LoggingSession _session = new();
    private readonly SimulatedTransport.State _demoState = new();
    private readonly SemaphoreSlim _probeLock = new(1, 1);
    private bool _polling;
    private bool _autoStartArmed = true;
    private bool _sawOutputOn;
    private bool _stopping;
    private IScpiTransport? _probeTransport;
    private PmxDevice? _probeDevice;
    private AppSettings _settings = new();
    private Stopwatch? _sessionStopwatch;
    private bool _blinkOn;
    private UiState _state = UiState.Disconnected;

    public MainForm()
    {
        Text = "PMX ロガー";
        MinimumSize = new Size(820, 860);
        ClientSize = new Size(900, 960);
        Icon = SystemIcons.Application;

        BuildUi();
        ApplyClassicButtonStyle(this);
        WireSessionEvents();

        _uiTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _uiTimer.Tick += UiTimer_Tick;
        _uiTimer.Start();

        Load += MainForm_Load;
        FormClosing += MainForm_FormClosing;
    }

    // ============================================================
    // UI 構築
    // ============================================================

    private void BuildUi()
    {
        var menuStrip = BuildMenu();
        Controls.Add(menuStrip);
        MainMenuStrip = menuStrip;

        var statusStrip = BuildStatusStrip();
        Controls.Add(statusStrip);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(8),
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 35));

        root.Controls.Add(BuildConnectionGroup(), 0, 0);
        root.Controls.Add(BuildLogSettingsGroup(), 0, 1);
        root.Controls.Add(BuildBigNumberPanel(), 0, 2);
        root.Controls.Add(BuildOutputControlGroup(), 0, 3);
        root.Controls.Add(BuildChartGroup(), 0, 4);
        root.Controls.Add(BuildButtonsPanel(), 0, 5);
        root.Controls.Add(BuildEventsGroup(), 0, 6);

        Controls.Add(root);
        root.BringToFront();
    }

    private MenuStrip BuildMenu()
    {
        var menuStrip = new MenuStrip();

        var fileMenu = new ToolStripMenuItem("ファイル(&F)");
        var openFolderItem = new ToolStripMenuItem("保存フォルダを開く(&O)");
        openFolderItem.Click += (_, _) => OpenOutputFolder();
        var exitItem = new ToolStripMenuItem("終了(&X)");
        exitItem.Click += (_, _) => Close();
        fileMenu.DropDownItems.Add(openFolderItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(exitItem);

        var viewMenu = new ToolStripMenuItem("表示(&V)");
        foreach (var (label, seconds) in ChartWindowOptions())
        {
            var item = new ToolStripMenuItem(label);
            item.Click += (_, _) => _cmbChartWindow.SelectedItem = label;
            viewMenu.DropDownItems.Add(item);
        }
        viewMenu.DropDownItems.Add(new ToolStripSeparator());
        _menuShowVoltage = new ToolStripMenuItem("電圧を表示(&1)") { CheckOnClick = true, Checked = true };
        _menuShowVoltage.Click += (_, _) => _chkShowVoltage.Checked = _menuShowVoltage.Checked;
        _menuShowCurrent = new ToolStripMenuItem("電流を表示(&2)") { CheckOnClick = true, Checked = true };
        _menuShowCurrent.Click += (_, _) => _chkShowCurrent.Checked = _menuShowCurrent.Checked;
        viewMenu.DropDownItems.Add(_menuShowVoltage);
        viewMenu.DropDownItems.Add(_menuShowCurrent);

        var helpMenu = new ToolStripMenuItem("ヘルプ(&H)");
        var connectHelpItem = new ToolStripMenuItem("接続のしかた(&C)");
        connectHelpItem.Click += (_, _) => new ConnectionHelpForm().ShowDialog(this);
        var aboutItem = new ToolStripMenuItem("バージョン情報(&A)");
        aboutItem.Click += (_, _) => MessageBox.Show(
            this, "PMX ロガー 1.0.0\r\nKikusui PMX18-5A 用 LAN データロガー",
            "バージョン情報", MessageBoxButtons.OK, MessageBoxIcon.Information);
        helpMenu.DropDownItems.Add(connectHelpItem);
        helpMenu.DropDownItems.Add(aboutItem);

        menuStrip.Items.Add(fileMenu);
        menuStrip.Items.Add(viewMenu);
        menuStrip.Items.Add(helpMenu);
        return menuStrip;
    }

    private StatusStrip BuildStatusStrip()
    {
        var statusStrip = new StatusStrip();
        _statusRecDot = new ToolStripStatusLabel("●") { ForeColor = Color.Gray };
        _statusElapsed = new ToolStripStatusLabel("経過 00:00:00") { BorderSides = ToolStripStatusLabelBorderSides.Left, BorderStyle = Border3DStyle.Etched };
        _statusRows = new ToolStripStatusLabel("0 行") { BorderSides = ToolStripStatusLabelBorderSides.Left, BorderStyle = Border3DStyle.Etched };
        _statusErrors = new ToolStripStatusLabel("エラー 0") { BorderSides = ToolStripStatusLabelBorderSides.Left, BorderStyle = Border3DStyle.Etched };
        _statusFile = new ToolStripStatusLabel(string.Empty) { Spring = true, TextAlign = ContentAlignment.MiddleLeft, BorderSides = ToolStripStatusLabelBorderSides.Left, BorderStyle = Border3DStyle.Etched };
        statusStrip.Items.Add(new ToolStripStatusLabel("記録中"));
        statusStrip.Items.Add(_statusRecDot);
        statusStrip.Items.Add(_statusElapsed);
        statusStrip.Items.Add(_statusRows);
        statusStrip.Items.Add(_statusErrors);
        statusStrip.Items.Add(_statusFile);
        return statusStrip;
    }

    private GroupBox BuildConnectionGroup()
    {
        var group = new GroupBox { Text = "接続", Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8) };

        var modeRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        modeRow.Controls.Add(new Label { Text = "接続方式", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        _rbUsb = new RadioButton { Text = "USB", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 12, 0) };
        _rbLan = new RadioButton { Text = "LAN", AutoSize = true, Margin = new Padding(0, 4, 20, 0) };
        _rbUsb.CheckedChanged += (_, _) => UpdateConnectionModeUi();
        modeRow.Controls.Add(_rbUsb);
        modeRow.Controls.Add(_rbLan);

        _btnConnect = new Button { Text = "接続", Width = 90, Margin = new Padding(20, 1, 4, 1) };
        _btnConnect.Click += BtnConnect_Click;
        _btnDisconnect = new Button { Text = "切断", Width = 90 };
        _btnDisconnect.Click += BtnDisconnect_Click;
        modeRow.Controls.Add(_btnConnect);
        modeRow.Controls.Add(_btnDisconnect);

        // --- LAN 用の行 ---
        _lanRow = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 4, AutoSize = true };
        _lanRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _lanRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _lanRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _lanRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _lanRow.Controls.Add(new Label { Text = "IP アドレス", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 0) }, 0, 0);
        _txtHost = new TextBox { Width = 150 };
        _lanRow.Controls.Add(_txtHost, 1, 0);
        _lanRow.Controls.Add(new Label { Text = "ポート", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(12, 6, 4, 0) }, 2, 0);
        _numPort = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = 5025, Width = 70 };
        _lanRow.Controls.Add(_numPort, 3, 0);

        // --- USB 用の行 ---
        _usbRow = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, AutoSize = true };
        _usbRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _usbRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _usbRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _usbRow.Controls.Add(new Label { Text = "USB 機器", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 0) }, 0, 0);
        _cmbUsbDevice = new ComboBox { Width = 340, DropDownStyle = ComboBoxStyle.DropDownList };
        _usbRow.Controls.Add(_cmbUsbDevice, 1, 0);
        _btnUsbRefresh = new Button { Text = "検索", Width = 80, Margin = new Padding(8, 1, 0, 1) };
        _btnUsbRefresh.Click += BtnUsbRefresh_Click;
        _usbRow.Controls.Add(_btnUsbRefresh, 2, 0);

        var statusLayout = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 0) };
        _lblConnDot = new Label { Text = "●", ForeColor = Color.Gray, AutoSize = true, Margin = new Padding(0, 3, 4, 0) };
        _lblConnStatus = new Label { Text = "未接続", AutoSize = true, Margin = new Padding(0, 3, 20, 0) };
        _chkDemoMode = new CheckBox { Text = "デモモード（機器なし）", AutoSize = true, Margin = new Padding(0, 1, 0, 0) };
        statusLayout.Controls.Add(_lblConnDot);
        statusLayout.Controls.Add(_lblConnStatus);
        statusLayout.Controls.Add(_chkDemoMode);

        _lblDeviceInfo = new Label { Text = "機器: -", AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 0) };

        group.Controls.Add(_lblDeviceInfo);
        group.Controls.Add(statusLayout);
        group.Controls.Add(_usbRow);
        group.Controls.Add(_lanRow);
        group.Controls.Add(modeRow);

        UpdateConnectionModeUi();
        return group;
    }

    private void UpdateConnectionModeUi()
    {
        _lanRow.Visible = !IsUsbMode;
        _usbRow.Visible = IsUsbMode;
    }

    private async void BtnUsbRefresh_Click(object? sender, EventArgs e) => await RefreshUsbAsync();

    private async Task RefreshUsbAsync()
    {
        _btnUsbRefresh.Enabled = false;
        _btnUsbRefresh.Text = "検索中...";
        try
        {
            var resources = await Task.Run(() => VisaTransport.FindUsbResources());
            var previouslySelected = _cmbUsbDevice.SelectedItem as string ?? _settings.UsbResource;
            _cmbUsbDevice.Items.Clear();
            _cmbUsbDevice.Items.AddRange(resources);

            if (resources.Length == 0)
            {
                AppendEvent("USB 機器が見つかりませんでした。ケーブル接続と VISA ランタイムの有無を確認してください。");
            }
            else
            {
                var idx = previouslySelected is not null ? Array.IndexOf(resources, previouslySelected) : -1;
                _cmbUsbDevice.SelectedIndex = idx >= 0 ? idx : 0;
                AppendEvent($"USB 機器を {resources.Length} 件見つけました。");
            }
        }
        finally
        {
            _btnUsbRefresh.Enabled = true;
            _btnUsbRefresh.Text = "検索";
        }
    }

    private GroupBox BuildLogSettingsGroup()
    {
        var group = new GroupBox { Text = "ログ設定", Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8) };

        var layout = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, AutoSize = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label { Text = "保存先", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 0) }, 0, 0);
        _txtOutputFolder = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 4, 3) };
        layout.Controls.Add(_txtOutputFolder, 1, 0);
        _btnBrowse = new Button { Text = "参照...", Width = 80 };
        _btnBrowse.Click += BtnBrowse_Click;
        layout.Controls.Add(_btnBrowse, 2, 0);

        layout.Controls.Add(new Label { Text = "ファイル名", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 0) }, 0, 1);
        _lblFilePreview = new Label { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 6, 0, 0) };
        layout.Controls.Add(_lblFilePreview, 1, 1);
        layout.SetColumnSpan(_lblFilePreview, 2);

        var optionsPanel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        optionsPanel.Controls.Add(new Label { Text = "取得間隔", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        _cmbInterval = new ComboBox { Width = 80, DropDownStyle = ComboBoxStyle.DropDown };
        _cmbInterval.Items.AddRange(new object[] { "100", "200", "500", "1000", "2000", "5000" });
        _cmbInterval.Margin = new Padding(0, 2, 4, 0);
        optionsPanel.Controls.Add(_cmbInterval);
        optionsPanel.Controls.Add(new Label { Text = "ms", AutoSize = true, Margin = new Padding(0, 6, 16, 0) });

        _chkMetaComments = new CheckBox { Text = "先頭にコメント行", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 16, 0) };
        _chkAutoReconnect = new CheckBox { Text = "自動再接続", AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 0) };
        optionsPanel.Controls.Add(_chkMetaComments);
        optionsPanel.Controls.Add(_chkAutoReconnect);

        _chkAutoMode = new CheckBox
        {
            Text = "自動モード（起動時に自動接続 / 出力ONで記録開始 / 出力OFFで記録停止）",
            AutoSize = true,
            Checked = true,
            Dock = DockStyle.Top,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Padding = new Padding(0, 4, 0, 4),
        };

        group.Controls.Add(optionsPanel);
        group.Controls.Add(layout);
        group.Controls.Add(_chkAutoMode);
        return group;
    }

    private Panel BuildBigNumberPanel()
    {
        var panel = new Panel { Dock = DockStyle.Top, Height = 90, Padding = new Padding(4) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 8));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 8));

        var bigFont = new Font("Segoe UI", 18f, FontStyle.Bold);
        _lblVoltage = new Label { Text = "--.---- V", Font = bigFont, ForeColor = Color.FromArgb(0, 90, 200), TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, AutoEllipsis = true };
        _lblCurrent = new Label { Text = "--.---- A", Font = bigFont, ForeColor = Color.FromArgb(210, 40, 40), TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, AutoEllipsis = true };
        _lblPower = new Label { Text = "--.---- W", Font = bigFont, ForeColor = Color.FromArgb(30, 30, 30), TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, AutoEllipsis = true };

        var badgeFont = new Font("Segoe UI", 11f, FontStyle.Bold);
        _lblMode = new Label { Text = "--", Font = badgeFont, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, BackColor = Color.Gainsboro };
        _lblOutput = new Label { Text = "--", Font = badgeFont, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill, BackColor = Color.Gainsboro };

        layout.Controls.Add(_lblVoltage, 0, 0);
        layout.Controls.Add(_lblCurrent, 1, 0);
        layout.Controls.Add(_lblPower, 2, 0);
        layout.Controls.Add(_lblMode, 3, 0);
        layout.Controls.Add(_lblOutput, 4, 0);

        _lblAlarm = new Label
        {
            Text = string.Empty,
            Dock = DockStyle.Bottom,
            Height = 22,
            ForeColor = Color.White,
            BackColor = Color.FromArgb(200, 30, 30),
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Visible = false,
        };

        panel.Controls.Add(layout);
        panel.Controls.Add(_lblAlarm);
        return panel;
    }

    private GroupBox BuildOutputControlGroup()
    {
        var group = new GroupBox { Text = "出力設定", Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8) };

        var layout = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };

        layout.Controls.Add(new Label { Text = "設定電圧", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        _numVoltageSet = new NumericUpDown
        {
            Minimum = 0,
            Maximum = (decimal)PmxDevice.MaxVoltage,
            DecimalPlaces = 3,
            Increment = 0.1m,
            Width = 90,
            Margin = new Padding(0, 3, 4, 3),
        };
        layout.Controls.Add(_numVoltageSet);
        layout.Controls.Add(new Label { Text = "V", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        _btnSetVoltage = new Button { Text = "電圧設定", Width = 90, Margin = new Padding(0, 1, 24, 1) };
        _btnSetVoltage.Click += BtnSetVoltage_Click;
        layout.Controls.Add(_btnSetVoltage);

        layout.Controls.Add(new Label { Text = "設定電流", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        _numCurrentSet = new NumericUpDown
        {
            Minimum = 0,
            Maximum = (decimal)PmxDevice.MaxCurrent,
            DecimalPlaces = 4,
            Increment = 0.01m,
            Width = 90,
            Margin = new Padding(0, 3, 4, 3),
        };
        layout.Controls.Add(_numCurrentSet);
        layout.Controls.Add(new Label { Text = "A", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        _btnSetCurrent = new Button { Text = "電流設定", Width = 90, Margin = new Padding(0, 1, 0, 1) };
        _btnSetCurrent.Click += BtnSetCurrent_Click;
        layout.Controls.Add(_btnSetCurrent);

        var outputRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 6, 0, 0) };
        outputRow.Controls.Add(new Label { Text = "出力", AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(0, 14, 8, 0) });
        var outputButtonFont = new Font("Segoe UI", 11f, FontStyle.Bold);
        _btnOutputOn = new Button { Text = "出力 ON", Width = 150, Height = 44, Font = outputButtonFont, ForeColor = Color.FromArgb(20, 120, 20), Margin = new Padding(0, 1, 10, 1) };
        _btnOutputOn.Click += (_, _) => SetOutput(true);
        outputRow.Controls.Add(_btnOutputOn);
        _btnOutputOff = new Button { Text = "出力 OFF", Width = 150, Height = 44, Font = outputButtonFont, ForeColor = Color.FromArgb(180, 20, 20), Margin = new Padding(0, 1, 0, 1) };
        _btnOutputOff.Click += (_, _) => SetOutput(false);
        outputRow.Controls.Add(_btnOutputOff);

        var noteLabel = new Label
        {
            Text = "※ 出力中の機器に直接反映されます。値をよく確認してから設定してください。",
            AutoSize = true,
            Dock = DockStyle.Top,
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 2, 0, 0),
        };

        group.Controls.Add(noteLabel);
        group.Controls.Add(outputRow);
        group.Controls.Add(layout);
        return group;
    }

    private async void SetOutput(bool on)
    {
        var device = GetActiveDevice();
        if (device is null) return;

        try
        {
            await WithProbeLockAsync(() => device.SetOutputAsync(on, CancellationToken.None));
            AppendEvent(on ? "出力を ON にしました" : "出力を OFF にしました");
        }
        catch (PmxIoException ex)
        {
            AppendEvent($"出力切替に失敗しました: {ex.Message}");
            MessageBox.Show(this, ex.Message, "設定エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void BtnSetVoltage_Click(object? sender, EventArgs e)
    {
        var device = GetActiveDevice();
        if (device is null) return;

        var value = (double)_numVoltageSet.Value;
        try
        {
            await WithProbeLockAsync(() => device.SetVoltageAsync(value, CancellationToken.None));
            AppendEvent($"電圧を {value:0.000} V に設定しました");
        }
        catch (PmxIoException ex)
        {
            AppendEvent($"電圧設定に失敗しました: {ex.Message}");
            MessageBox.Show(this, ex.Message, "設定エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void BtnSetCurrent_Click(object? sender, EventArgs e)
    {
        var device = GetActiveDevice();
        if (device is null) return;

        var value = (double)_numCurrentSet.Value;
        try
        {
            await WithProbeLockAsync(() => device.SetCurrentAsync(value, CancellationToken.None));
            AppendEvent($"電流を {value:0.0000} A に設定しました");
        }
        catch (PmxIoException ex)
        {
            AppendEvent($"電流設定に失敗しました: {ex.Message}");
            MessageBox.Show(this, ex.Message, "設定エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>現在アクティブな（記録中ならセッション内の、そうでなければ確認用の）PmxDevice。</summary>
    private PmxDevice? GetActiveDevice() =>
        (_state == UiState.Recording || _state == UiState.Reconnecting) ? _session.Device : _probeDevice;

    private GroupBox BuildChartGroup()
    {
        var group = new GroupBox { Text = "グラフ", Dock = DockStyle.Fill, Padding = new Padding(8) };

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        toolbar.Controls.Add(new Label { Text = "表示範囲", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        _cmbChartWindow = new ComboBox { Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var (label, _) in ChartWindowOptions()) _cmbChartWindow.Items.Add(label);
        _cmbChartWindow.SelectedIndex = 1; // 1分
        _cmbChartWindow.SelectedIndexChanged += (_, _) => ApplyChartWindow();
        toolbar.Controls.Add(_cmbChartWindow);

        _chkShowVoltage = new CheckBox { Text = "電圧", AutoSize = true, Checked = true, Margin = new Padding(16, 4, 0, 0) };
        _chkShowVoltage.CheckedChanged += (_, _) => { _chart.ShowVoltage = _chkShowVoltage.Checked; _menuShowVoltage.Checked = _chkShowVoltage.Checked; _chart.Invalidate(); };
        _chkShowCurrent = new CheckBox { Text = "電流", AutoSize = true, Checked = true, Margin = new Padding(8, 4, 0, 0) };
        _chkShowCurrent.CheckedChanged += (_, _) => { _chart.ShowCurrent = _chkShowCurrent.Checked; _menuShowCurrent.Checked = _chkShowCurrent.Checked; _chart.Invalidate(); };
        toolbar.Controls.Add(_chkShowVoltage);
        toolbar.Controls.Add(_chkShowCurrent);

        _chart = new StripChartControl { Dock = DockStyle.Fill };

        group.Controls.Add(_chart);
        group.Controls.Add(toolbar);
        return group;
    }

    private FlowLayoutPanel BuildButtonsPanel()
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 6, 0, 6) };
        _btnStart = new Button { Text = "● ログ開始", Width = 120, Height = 32, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        _btnStart.Click += BtnStart_Click;
        _btnStop = new Button { Text = "■ ログ停止", Width = 120, Height = 32 };
        _btnStop.Click += BtnStop_Click;
        _btnOpenFolder = new Button { Text = "保存フォルダを開く", Width = 150, Height = 32, Margin = new Padding(20, 3, 3, 3) };
        _btnOpenFolder.Click += (_, _) => OpenOutputFolder();
        panel.Controls.Add(_btnStart);
        panel.Controls.Add(_btnStop);
        panel.Controls.Add(_btnOpenFolder);

        panel.Controls.Add(new Label { Text = "マーカー", AutoSize = true, Margin = new Padding(20, 9, 4, 0) });
        _cmbMarker = new ComboBox { Width = 120, DropDownStyle = ComboBoxStyle.DropDown, Margin = new Padding(3, 6, 3, 3) };
        _cmbMarker.Items.AddRange(new object[] { "待機", "生成開始", "生成終了" });
        _cmbMarker.SelectedIndex = 1;
        _btnMarker = new Button { Text = "挿入", Width = 60, Height = 32 };
        _btnMarker.Click += (_, _) =>
        {
            var label = _cmbMarker.Text.Trim();
            if (label.Length > 0)
            {
                _session.AddMarker(label);
            }
        };
        panel.Controls.Add(_cmbMarker);
        panel.Controls.Add(_btnMarker);
        return panel;
    }

    private GroupBox BuildEventsGroup()
    {
        var group = new GroupBox { Text = "イベント", Dock = DockStyle.Fill, Padding = new Padding(4) };
        _lstEvents = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), IntegralHeight = false };
        group.Controls.Add(_lstEvents);
        return group;
    }

    private static IEnumerable<(string Label, double Seconds)> ChartWindowOptions()
    {
        yield return ("30秒", 30);
        yield return ("1分", 60);
        yield return ("5分", 300);
        yield return ("10分", 600);
        yield return ("全体", 0);
    }

    /// <summary>
    /// 150% 等の一部の DPI 拡大率では、既定の FlatStyle.Standard/System の無効化(disabled)
    /// ボタンの文字が .NET WinForms の描画不具合で潰れることがある。FlatStyle.System に
    /// 固定するとネイティブ描画になり回避できる。副次的に古典的な Windows の見た目にもなる。
    /// </summary>
    private static void ApplyClassicButtonStyle(Control root)
    {
        foreach (Control control in root.Controls)
        {
            switch (control)
            {
                case Button button:
                    button.FlatStyle = FlatStyle.System;
                    break;
                case CheckBox checkBox:
                    checkBox.FlatStyle = FlatStyle.System;
                    break;
                case RadioButton radioButton:
                    radioButton.FlatStyle = FlatStyle.System;
                    break;
            }

            if (control.HasChildren)
            {
                ApplyClassicButtonStyle(control);
            }
        }
    }

    // ============================================================
    // 起動 / 終了
    // ============================================================

    private async void MainForm_Load(object? sender, EventArgs e)
    {
        _settings = AppSettings.Load();
        _rbUsb.Checked = _settings.ConnectionMode != "LAN";
        _rbLan.Checked = _settings.ConnectionMode == "LAN";
        _txtHost.Text = _settings.Host;
        _numPort.Value = _settings.Port is >= 1 and <= 65535 ? _settings.Port : 5025;
        _txtOutputFolder.Text = _settings.OutputFolder;
        _chkAutoMode.Checked = _settings.AutoMode;
        _cmbInterval.Text = _settings.IntervalMs.ToString();
        _chkMetaComments.Checked = _settings.WriteMetaComments;
        _chkAutoReconnect.Checked = _settings.AutoReconnect;
        _chkShowVoltage.Checked = _settings.ShowVoltage;
        _chkShowCurrent.Checked = _settings.ShowCurrent;

        var idx = Array.FindIndex(ChartWindowOptions().ToArray(), o => o.Label == _settings.ChartWindow);
        _cmbChartWindow.SelectedIndex = idx >= 0 ? idx : 1;

        if (_settings.WindowWidth > 200 && _settings.WindowHeight > 200)
        {
            // 保存された値が現在の画面より大きい場合（別モニタで保存した等）に備えてクランプする。
            var workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            var w = Math.Min(_settings.WindowWidth, workingArea.Width);
            var h = Math.Min(_settings.WindowHeight, workingArea.Height);
            ClientSize = new Size(w, h);
        }
        if (_settings.WindowX >= 0 && _settings.WindowY >= 0)
        {
            StartPosition = FormStartPosition.Manual;
            Location = new Point(_settings.WindowX, _settings.WindowY);
        }

        UpdateFilePreview();
        ApplyChartWindow();
        ApplyUiState(UiState.Disconnected);

        if (IsUsbMode)
        {
            await RefreshUsbAsync();
            if (_chkAutoMode.Checked && _cmbUsbDevice.Items.Count > 0 && !_chkDemoMode.Checked)
            {
                await ConnectProbeAsync(silent: true);
            }
        }
    }

    private async void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_state == UiState.Recording || _state == UiState.Reconnecting)
        {
            var result = MessageBox.Show(this, "記録中です。記録を停止して終了しますか？", "確認",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            if (result != DialogResult.OK)
            {
                e.Cancel = true;
                return;
            }

            e.Cancel = true; // 停止処理が終わるまでいったんキャンセルし、完了後に自前で閉じる
            Enabled = false;
            await _session.StopAsync();
            Enabled = true;
            SaveSettings();
            Close();
            return;
        }

        if (_probeTransport is not null)
        {
            await _probeTransport.DisposeAsync();
            _probeTransport = null;
        }
        _probeDevice = null;

        SaveSettings();
    }

    private void SaveSettings()
    {
        _settings.ConnectionMode = IsUsbMode ? "USB" : "LAN";
        _settings.UsbResource = _cmbUsbDevice.SelectedItem as string ?? _settings.UsbResource;
        _settings.Host = _txtHost.Text.Trim();
        _settings.Port = (int)_numPort.Value;
        _settings.OutputFolder = _txtOutputFolder.Text.Trim();
        _settings.AutoMode = _chkAutoMode.Checked;
        _settings.IntervalMs = int.TryParse(_cmbInterval.Text, out var ms) ? ms : _settings.IntervalMs;
        _settings.WriteMetaComments = _chkMetaComments.Checked;
        _settings.AutoReconnect = _chkAutoReconnect.Checked;
        _settings.ShowVoltage = _chkShowVoltage.Checked;
        _settings.ShowCurrent = _chkShowCurrent.Checked;
        _settings.ChartWindow = _cmbChartWindow.SelectedItem?.ToString() ?? _settings.ChartWindow;
        if (WindowState == FormWindowState.Normal)
        {
            // 最大化中のサイズをそのまま保存すると、次回起動時に画面をはみ出す巨大なウィンドウに
            // なってしまうため、通常状態のときだけ位置・サイズを記録する。
            _settings.WindowX = Location.X;
            _settings.WindowY = Location.Y;
            _settings.WindowWidth = ClientSize.Width;
            _settings.WindowHeight = ClientSize.Height;
        }
        try { _settings.Save(); } catch { /* 保存できなくても致命的ではない */ }
    }

    // ============================================================
    // 接続
    // ============================================================

    private async void BtnConnect_Click(object? sender, EventArgs e)
    {
        if (!ValidateConnectionInputs())
        {
            return;
        }

        await ConnectProbeAsync();
    }

    /// <summary>現在の UI 選択（デモ / USB / LAN）に応じたトランスポートを生成する。</summary>
    private IScpiTransport CreateTransport()
    {
        if (_chkDemoMode.Checked)
        {
            return new SimulatedTransport(_demoState);
        }
        if (IsUsbMode)
        {
            var resource = (string)_cmbUsbDevice.SelectedItem!;
            return new VisaTransport(resource);
        }
        return new ScpiSocketClient(_txtHost.Text.Trim(), (int)_numPort.Value);
    }

    private async Task<bool> ConnectProbeAsync(bool silent = false)
    {
        ApplyUiState(UiState.Connecting);
        try
        {
            _probeTransport = CreateTransport();
            await _probeTransport.ConnectAsync(CancellationToken.None);
            _probeDevice = new PmxDevice(_probeTransport);
            var idn = await _probeDevice.IdentifyAsync(CancellationToken.None);

            _lblDeviceInfo.Text = $"機器: {idn}";
            AppendEvent($"接続しました ({idn})");

            // 設定欄を機器の現在値に合わせる（0 V のまま「設定」を押して出力が落ちる事故を防ぐ）。
            try
            {
                var (setV, setI) = await _probeDevice.ReadSettingsAsync(CancellationToken.None);
                _numVoltageSet.Value = Math.Clamp((decimal)setV, _numVoltageSet.Minimum, _numVoltageSet.Maximum);
                _numCurrentSet.Value = Math.Clamp((decimal)setI, _numCurrentSet.Minimum, _numCurrentSet.Maximum);
            }
            catch (Exception ex) when (ex is PmxIoException or PmxProtocolException)
            {
                AppendEvent("現在の設定値を読み出せませんでした。設定前に値を確認してください。");
            }

            _autoStartArmed = true;
            ApplyUiState(UiState.Connected);
            return true;
        }
        catch (Exception ex) when (ex is PmxIoException or PmxProtocolException)
        {
            if (_probeTransport is not null)
            {
                await _probeTransport.DisposeAsync();
                _probeTransport = null;
            }
            _probeDevice = null;
            ApplyUiState(UiState.Disconnected);
            if (silent)
            {
                AppendEvent($"自動接続に失敗しました: {ex.Message}");
            }
            else
            {
                MessageBox.Show(this, ex.Message, "接続エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }
    }

    private async void BtnDisconnect_Click(object? sender, EventArgs e)
    {
        if (_probeTransport is not null)
        {
            await _probeTransport.DisposeAsync();
            _probeTransport = null;
        }
        _probeDevice = null;
        _lblDeviceInfo.Text = "機器: -";
        AppendEvent("切断しました");
        ApplyUiState(UiState.Disconnected);
    }

    private bool ValidateConnectionInputs()
    {
        if (_chkDemoMode.Checked)
        {
            return true;
        }

        if (IsUsbMode)
        {
            if (_cmbUsbDevice.SelectedItem is null)
            {
                MessageBox.Show(this, "「検索」を押して USB 機器を選択してください。", "入力エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        if (string.IsNullOrEmpty(_txtHost.Text.Trim()))
        {
            MessageBox.Show(this, "IP アドレスを入力してください。", "入力エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        return true;
    }

    // ============================================================
    // ログ開始 / 停止
    // ============================================================

    private async void BtnStart_Click(object? sender, EventArgs e) => await StartLoggingAsync(auto: false);

    private async Task StartLoggingAsync(bool auto)
    {
        if (_state != UiState.Connected)
        {
            return;
        }

        if (!ValidateLoggingInputs(out var errors))
        {
            if (auto)
            {
                AppendEvent("自動記録を開始できません: " + string.Join(" / ", errors));
            }
            else
            {
                MessageBox.Show(this, string.Join("\r\n", errors), "入力エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return;
        }

        // 確認用接続を使っている処理（定期確認・設定変更）が終わるのを待つ。
        await _probeLock.WaitAsync();
        _probeLock.Release();

        var isUsb = IsUsbMode && !_chkDemoMode.Checked;

        // SCPI-RAW/USBTMC は同時 1 接続が前提のため、記録用の接続を開く前に確認用の接続を解放する。
        if (_probeTransport is not null)
        {
            await _probeTransport.DisposeAsync();
            _probeTransport = null;
        }
        _probeDevice = null;

        ApplyUiState(UiState.Connecting);

        var intervalMs = Math.Max(100, int.Parse(_cmbInterval.Text));
        var options = new LoggingOptions
        {
            Host = isUsb ? (string)_cmbUsbDevice.SelectedItem! : _txtHost.Text.Trim(),
            Port = isUsb ? 0 : (int)_numPort.Value,
            OutputFolder = _txtOutputFolder.Text.Trim(),
            FilePrefix = string.IsNullOrWhiteSpace(_settings.FilePrefix) ? "pmx_log" : _settings.FilePrefix.Trim(),
            IntervalMs = intervalMs,
            WriteMetaComments = _chkMetaComments.Checked,
            AutoReconnect = _chkAutoReconnect.Checked,
            Transport = CreateTransport(),
        };

        _chart.ClearData();
        _lstEvents.Items.Clear();
        _lblAlarm.Visible = false;
        _sessionStopwatch = Stopwatch.StartNew();
        _sawOutputOn = false;
        _stopping = false;
        _autoStartArmed = false;

        try
        {
            await _session.StartAsync(options);
            ApplyUiState(UiState.Recording);
            _statusFile.Text = Path.GetFileName(_session.CsvFilePath ?? string.Empty);
        }
        catch (Exception ex) when (ex is PmxIoException or PmxProtocolException or IOException or UnauthorizedAccessException)
        {
            AppendEvent($"記録開始に失敗しました: {ex.Message}");
            if (!auto)
            {
                MessageBox.Show(this, ex.Message, "記録開始エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            ApplyUiState(UiState.Disconnected);
        }
    }

    private async void BtnStop_Click(object? sender, EventArgs e) => await StopLoggingAsync(auto: false);

    private async Task StopLoggingAsync(bool auto)
    {
        if (_stopping || (_state != UiState.Recording && _state != UiState.Reconnecting))
        {
            return;
        }

        _stopping = true;
        // 手動停止のときは、出力が ON のままでも直後に自動再開しないよう、一度 OFF を見るまで待つ。
        _autoStartArmed = auto;
        ApplyUiState(UiState.Connecting);
        await _session.StopAsync();
        AppendEvent(auto ? "出力 OFF を検出したため記録を停止しました" : "記録を停止しました");

        // 「接続済み・停止中」の状態に戻すため、確認用接続を張り直す。
        var reconnected = await ConnectProbeAsync(silent: auto);
        _autoStartArmed = auto;
        if (!reconnected)
        {
            ApplyUiState(UiState.Disconnected);
        }
    }

    private bool ValidateLoggingInputs(out List<string> errors)
    {
        errors = new List<string>();

        if (string.IsNullOrWhiteSpace(_txtOutputFolder.Text))
        {
            errors.Add("保存先フォルダを指定してください。");
        }
        else
        {
            try
            {
                Directory.CreateDirectory(_txtOutputFolder.Text.Trim());
                var testFile = Path.Combine(_txtOutputFolder.Text.Trim(), $".write_test_{Guid.NewGuid():N}.tmp");
                File.WriteAllText(testFile, string.Empty);
                File.Delete(testFile);
            }
            catch (Exception ex)
            {
                errors.Add($"保存先フォルダに書き込めません: {ex.Message}");
            }
        }

        if (!int.TryParse(_cmbInterval.Text, out var ms))
        {
            errors.Add("取得間隔は数値で入力してください。");
        }
        else if (ms < 100 || ms > 3_600_000)
        {
            errors.Add("取得間隔は 100〜3600000 ms の範囲で入力してください。");
        }

        return errors.Count == 0;
    }

    // ============================================================
    // セッションイベント（バックグラウンドスレッドから発火するため BeginInvoke で戻す）
    // ============================================================

    private void WireSessionEvents()
    {
        _session.SampleRecorded += (_, sample) => SafeInvoke(() => OnSampleRecorded(sample));
        _session.EventLogged += (_, msg) => SafeInvoke(() => AppendEvent(msg));
        _session.StateChanged += (_, state) => SafeInvoke(() => OnSessionStateChanged(state));
    }

    private void SafeInvoke(Action action)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }
        try
        {
            BeginInvoke(action);
        }
        catch (ObjectDisposedException)
        {
            // フォームが閉じる直前の取りこぼしは無視する。
        }
    }

    private void OnSampleRecorded(Sample sample)
    {
        _lblVoltage.Text = $"{sample.Voltage:F4} V";
        _lblCurrent.Text = $"{sample.Current:F4} A";
        _lblPower.Text = $"{sample.Power:F4} W";

        _lblMode.Text = sample.Status.ModeText;
        _lblMode.BackColor = sample.Status.IsCc ? Color.FromArgb(255, 210, 130) : sample.Status.IsCv ? Color.FromArgb(180, 220, 255) : Color.Gainsboro;

        _lblOutput.Text = sample.Status.OutputText;
        _lblOutput.BackColor = sample.Status.IsOutputOn ? Color.FromArgb(180, 235, 180) : Color.Gainsboro;

        if (sample.Status.HasAlarm)
        {
            _lblAlarm.Text = $"アラーム: {sample.Status.AlarmText}";
            _lblAlarm.Visible = true;
        }

        _chart.AddSample(sample.ElapsedSeconds, sample.Voltage, sample.Current);

        if (sample.Status.IsOutputOn)
        {
            _sawOutputOn = true;
        }
        else if (_sawOutputOn && _chkAutoMode.Checked && !_stopping && _state == UiState.Recording)
        {
            _ = StopLoggingAsync(auto: true);
        }

        _blinkOn = !_blinkOn;
        _statusRecDot.ForeColor = _blinkOn ? Color.Red : Color.FromArgb(255, 180, 180);
        _statusRows.Text = $"{_session.RecordedRows} 行 / 積算 {sample.EnergyJoules:F2} J ({sample.EnergyWattHours:F4} Wh)";
        _statusErrors.Text = $"エラー {_session.ErrorCount}";
    }

    private void OnSessionStateChanged(SessionState state)
    {
        switch (state)
        {
            case SessionState.Reconnecting:
                ApplyUiState(UiState.Reconnecting);
                break;
            case SessionState.Running:
                if (_state != UiState.Recording)
                {
                    ApplyUiState(UiState.Recording);
                }
                break;
        }
    }

    private async Task WithProbeLockAsync(Func<Task> action)
    {
        await _probeLock.WaitAsync();
        try
        {
            await action();
        }
        finally
        {
            _probeLock.Release();
        }
    }

    /// <summary>未記録で接続中のとき、電圧・電流・出力状態を表示し、出力 ON を検出したら自動で記録を始める。</summary>
    private async void PollProbeAsync()
    {
        if (_polling || _state != UiState.Connected || _probeDevice is null || !_probeLock.Wait(0))
        {
            return;
        }

        _polling = true;
        var startNow = false;
        try
        {
            var device = _probeDevice;
            var (v, i) = await device.ReadMeasurementAsync(CancellationToken.None);
            var st = await device.ReadStatusAsync(CancellationToken.None);
            if (_state != UiState.Connected)
            {
                return;
            }

            _lblVoltage.Text = $"{v:F4} V";
            _lblCurrent.Text = $"{i:F4} A";
            _lblPower.Text = $"{v * i:F4} W";
            _lblMode.Text = st.ModeText;
            _lblMode.BackColor = st.IsCc ? Color.FromArgb(255, 210, 130) : st.IsCv ? Color.FromArgb(180, 220, 255) : Color.Gainsboro;
            _lblOutput.Text = st.OutputText;
            _lblOutput.BackColor = st.IsOutputOn ? Color.FromArgb(180, 235, 180) : Color.Gainsboro;

            if (!st.IsOutputOn)
            {
                _autoStartArmed = true;
            }
            else if (_chkAutoMode.Checked && _autoStartArmed)
            {
                _autoStartArmed = false;
                startNow = true;
            }
        }
        catch (Exception ex) when (ex is PmxIoException or PmxProtocolException)
        {
            // 一時的な通信失敗は次の周期で再試行する。
        }
        finally
        {
            _polling = false;
            _probeLock.Release();
        }

        if (startNow)
        {
            AppendEvent("出力 ON を検出したため記録を開始します");
            await StartLoggingAsync(auto: true);
        }
    }

    private void UiTimer_Tick(object? sender, EventArgs e)
    {
        PollProbeAsync();
        if (_sessionStopwatch is not null && (_state == UiState.Recording || _state == UiState.Reconnecting))
        {
            _statusElapsed.Text = $"経過 {_sessionStopwatch.Elapsed:hh\\:mm\\:ss}";
        }
    }

    // ============================================================
    // UI 状態管理
    // ============================================================

    private void ApplyUiState(UiState state)
    {
        _state = state;

        var connecting = state == UiState.Connecting;
        var connected = state == UiState.Connected;
        var recording = state == UiState.Recording;
        var reconnecting = state == UiState.Reconnecting;
        var disconnected = state == UiState.Disconnected;

        _rbUsb.Enabled = disconnected;
        _rbLan.Enabled = disconnected;
        _txtHost.Enabled = disconnected;
        _numPort.Enabled = disconnected;
        _cmbUsbDevice.Enabled = disconnected;
        _btnUsbRefresh.Enabled = disconnected;
        _chkDemoMode.Enabled = disconnected;
        _btnConnect.Enabled = disconnected;
        _btnDisconnect.Enabled = connected;

        var settingsEnabled = disconnected || connected;
        _txtOutputFolder.Enabled = settingsEnabled;
        _btnBrowse.Enabled = settingsEnabled;
        _cmbInterval.Enabled = settingsEnabled;
        _chkMetaComments.Enabled = settingsEnabled;
        _chkAutoReconnect.Enabled = settingsEnabled;

        _btnStart.Enabled = connected;
        _btnStop.Enabled = recording || reconnecting;
        _cmbMarker.Enabled = recording;
        _btnMarker.Enabled = recording;

        var deviceControlEnabled = connected || recording;
        _numVoltageSet.Enabled = deviceControlEnabled;
        _btnSetVoltage.Enabled = deviceControlEnabled;
        _numCurrentSet.Enabled = deviceControlEnabled;
        _btnSetCurrent.Enabled = deviceControlEnabled;
        _btnOutputOn.Enabled = deviceControlEnabled;
        _btnOutputOff.Enabled = deviceControlEnabled;

        switch (state)
        {
            case UiState.Disconnected:
                _lblConnDot.ForeColor = Color.Gray;
                _lblConnStatus.Text = "未接続";
                _lblConnStatus.ForeColor = SystemColors.ControlText;
                _lblVoltage.Text = "--.---- V";
                _lblCurrent.Text = "--.---- A";
                _lblPower.Text = "--.---- W";
                _lblMode.Text = "--";
                _lblMode.BackColor = Color.Gainsboro;
                _lblOutput.Text = "--";
                _lblOutput.BackColor = Color.Gainsboro;
                _statusRecDot.ForeColor = Color.Gray;
                _statusFile.Text = string.Empty;
                break;
            case UiState.Connecting:
                _lblConnDot.ForeColor = Color.Orange;
                _lblConnStatus.Text = "接続中...";
                _lblConnStatus.ForeColor = SystemColors.ControlText;
                break;
            case UiState.Connected:
                _lblConnDot.ForeColor = Color.Green;
                _lblConnStatus.Text = "接続済み";
                _lblConnStatus.ForeColor = SystemColors.ControlText;
                _statusRecDot.ForeColor = Color.Gray;
                break;
            case UiState.Recording:
                _lblConnDot.ForeColor = Color.Green;
                _lblConnStatus.Text = "記録中";
                _lblConnStatus.ForeColor = SystemColors.ControlText;
                break;
            case UiState.Reconnecting:
                _lblConnDot.ForeColor = Color.Orange;
                _lblConnStatus.Text = "再接続中...";
                _lblConnStatus.ForeColor = Color.DarkOrange;
                break;
        }
    }

    // ============================================================
    // 補助
    // ============================================================

    private void BtnBrowse_Click(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "ログの保存先フォルダを選択してください",
            SelectedPath = Directory.Exists(_txtOutputFolder.Text) ? _txtOutputFolder.Text : string.Empty,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _txtOutputFolder.Text = dialog.SelectedPath;
        }
    }

    private void UpdateFilePreview()
    {
        var prefix = string.IsNullOrWhiteSpace(_settings.FilePrefix) ? "pmx_log" : _settings.FilePrefix.Trim();
        _lblFilePreview.Text = $"{prefix}_開始日時.csv（記録開始時刻から自動で付きます）";
    }

    private void ApplyChartWindow()
    {
        var options = ChartWindowOptions().ToArray();
        var idx = _cmbChartWindow.SelectedIndex;
        if (idx < 0 || idx >= options.Length) idx = 1;
        _chart.WindowSeconds = options[idx].Seconds;
        _chart.Invalidate();
    }

    private void OpenOutputFolder()
    {
        var folder = _txtOutputFolder.Text.Trim();
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"フォルダを開けませんでした: {ex.Message}", "エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AppendEvent(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss} {message}";
        _lstEvents.Items.Add(line);
        _lstEvents.TopIndex = Math.Max(0, _lstEvents.Items.Count - 1);
        if (_lstEvents.Items.Count > 2000)
        {
            _lstEvents.Items.RemoveAt(0);
        }
    }
}
