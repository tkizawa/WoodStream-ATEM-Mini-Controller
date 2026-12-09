using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AtemSharp;
using AtemSharp.Commands.MixEffects;
using AtemSharp.Commands.MixEffects.Key;
using AtemSharp.Commands.MixEffects.Transition;
using AtemSharp.State.Video.MixEffect;
using AtemSharp.State.Video.MixEffect.UpstreamKeyer;

namespace ATEMController;

public partial class MainWindow : Window
{
    private const byte MixEffectId = 0;
    private const byte PipKeyerId = 0;
    private readonly Button[] _programButtons;
    private readonly Button[] _previewButtons;
    private readonly DispatcherTimer _stateTimer;
    private readonly Dictionary<ushort, string> _inputNames = [];
    private IAtemSwitcher? _atem;
    private MixEffect? _mixEffect;
    private CancellationTokenSource? _operationCancellation;
    private bool _isSimulation;
    private bool _simulationPipOn;
    private ushort _programInput = 1;
    private ushort _previewInput = 2;
    private bool _isBusy;
    private bool _isClosing;
    private bool IsConnected => _isSimulation || _atem is not null;
    private UpstreamKeyer? PipKeyer =>
        _mixEffect?.UpstreamKeyers.FirstOrDefault(keyer => keyer.Id == PipKeyerId);

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = $"v{typeof(MainWindow).Assembly.GetName().Version}";
        _programButtons = [ProgramInput1Button, ProgramInput2Button, ProgramInput3Button, ProgramInput4Button];
        _previewButtons = [PreviewInput1Button, PreviewInput2Button, PreviewInput3Button, PreviewInput4Button];
        _stateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _stateTimer.Tick += (_, _) => RefreshSwitcherState();
        UpdateControls();
        UpdateBusUi();
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        if (IsConnected)
        {
            await DisconnectAsync();
            return;
        }

        if (SimulationModeCheckBox.IsChecked == true)
        {
            StartSimulation();
            return;
        }

        var host = HostTextBox.Text.Trim();
        if (!IPAddress.TryParse(host, out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            SetStatus("有効なIPv4アドレスを入力してください。", isError: true);
            return;
        }

        var candidate = new Library().CreateAtemSwitcher(address.ToString());
        SetBusy(true);
        SetStatus($"{address} に接続しています...");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            _operationCancellation = timeout;
            await candidate.ConnectAsync(timeout.Token);

            var mixEffect = candidate.State.Video.MixEffects.FirstOrDefault(effect => effect.Id == MixEffectId)
                ?? throw new InvalidOperationException("ATEMからMix Effectの状態を取得できませんでした。");

            _atem = candidate;
            _mixEffect = mixEffect;
            LoadConnectedState(candidate);
            _stateTimer.Start();
            SetConnectionState(true);
            SetStatus($"接続しました: {address}");
        }
        catch (OperationCanceledException)
        {
            _atem = null;
            _mixEffect = null;
            var cleanupError = await DisposeAfterFailureAsync(candidate);
            SetStatus(CombineError("接続がタイムアウトしました。ATEMの電源、IPアドレス、ネットワークを確認してください。", cleanupError), isError: true);
        }
        catch (Exception ex)
        {
            _atem = null;
            _mixEffect = null;
            var cleanupError = await DisposeAfterFailureAsync(candidate);
            SetStatus(CombineError($"接続に失敗しました: {ex.Message}", cleanupError), isError: true);
        }
        finally
        {
            _operationCancellation = null;
            SetBusy(false);
            UpdateControls();
            if (_isClosing)
            {
                await CompletePendingCloseAsync();
            }
        }
    }

    private async Task DisconnectAsync()
    {
        if (!IsConnected || _isBusy)
        {
            return;
        }

        if (_isSimulation)
        {
            _isSimulation = false;
            _inputNames.Clear();
            SetConnectionState(false);
            UpdateBusUi();
            SetStatus("シミュレーションを終了しました。");
            return;
        }

        var atem = _atem;
        if (atem is null)
        {
            return;
        }

        SetBusy(true);
        SetStatus("切断しています...");

        try
        {
            await atem.DisposeAsync();
            SetStatus("切断しました。");
        }
        catch (Exception ex)
        {
            SetStatus($"切断中にエラーが発生しました: {ex.Message}", isError: true);
        }
        finally
        {
            _stateTimer.Stop();
            _atem = null;
            _mixEffect = null;
            _inputNames.Clear();
            SetConnectionState(false);
            SetBusy(false);
            UpdateBusUi();
            if (_isClosing)
            {
                Close();
            }
        }
    }

    private void LoadConnectedState(IAtemSwitcher atem)
    {
        _inputNames.Clear();
        foreach (var input in atem.State.Video.Inputs)
        {
            var name = input.AreNamesDefault || string.IsNullOrWhiteSpace(input.ShortName)
                ? input.LongName
                : input.ShortName;

            if (!string.IsNullOrWhiteSpace(name))
            {
                _inputNames[input.InputId] = name;
            }
        }

        _programInput = _mixEffect!.ProgramInput;
        _previewInput = _mixEffect.PreviewInput;
        UpdateBusUi();
    }

    private void StartSimulation()
    {
        _isSimulation = true;
        _programInput = 1;
        _previewInput = 2;
        _simulationPipOn = false;
        _inputNames.Clear();
        _inputNames[1] = "Camera A";
        _inputNames[2] = "Camera B";
        _inputNames[3] = "Gameplay";
        _inputNames[4] = "Slides";
        UpdateBusUi();
        SetConnectionState(true);
        SetStatus("シミュレーション中です。実機には接続せず、操作を画面上で再現します。");
    }

    private void SimulationModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (IsConnected)
        {
            return;
        }

        UpdateControls();
        SetStatus(SimulationModeCheckBox.IsChecked == true
            ? "シミュレーションモードです。開始すると実機へは接続しません。"
            : "ATEMのIPアドレスを確認して接続してください");
    }

    private async void DiscoveryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || IsConnected || SimulationModeCheckBox.IsChecked == true)
        {
            return;
        }

        SetBusy(true);
        DiscoveryResults.ItemsSource = null;
        SetStatus(DiscoveryText("DiscoverySearching"));
        try
        {
            using var cancellation = new CancellationTokenSource();
            _operationCancellation = cancellation;
            var devices = await AtemDiscovery.FindAsync(DiscoveryText("DiscoveryUnknown"), cancellation.Token);
            DiscoveryResults.ItemsSource = devices;
            SetStatus(devices.Count == 0
                ? DiscoveryText("DiscoveryNone")
                : string.Format(DiscoveryText("DiscoveryFound"), devices.Count));
        }
        catch (OperationCanceledException) when (_isClosing)
        {
        }
        catch (Exception ex)
        {
            SetStatus(string.Format(DiscoveryText("DiscoveryError"), ex.Message), isError: true);
        }
        finally
        {
            _operationCancellation = null;
            SetBusy(false);
            if (_isClosing)
            {
                await CompletePendingCloseAsync();
            }
        }
    }

    private void DiscoveryResults_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isBusy && !IsConnected && SimulationModeCheckBox.IsChecked != true
            && DiscoveryResults.SelectedItem is DiscoveredDevice device)
        {
            HostTextBox.Text = device.Address;
            SetStatus(DiscoveryText("DiscoverySelected"));
        }
    }

    private string DiscoveryText(string key) => (string)FindResource(key);

    private void RefreshSwitcherState()
    {
        if (_atem is null || _mixEffect is null)
        {
            return;
        }

        var programInput = _mixEffect.ProgramInput;
        var previewInput = _mixEffect.PreviewInput;
        UpdatePipUi();
        if (programInput == _programInput && previewInput == _previewInput)
        {
            return;
        }

        _programInput = programInput;
        _previewInput = previewInput;
        UpdateBusUi();
    }

    private async void ProgramSource_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetInputId(sender, out var inputId) || !IsConnected
            || (!_isSimulation && (_atem is null || _mixEffect is null)))
        {
            return;
        }

        await RunControlAsync(
            _isSimulation ? null : () =>
            {
                var command = new ProgramInputCommand(_mixEffect!) { Source = inputId };
                return _atem!.SendCommandAsync(command);
            },
            () => _programInput = inputId,
            $"Programを{GetSourceLabel(inputId)}に切り替えました。");
    }

    private async void PreviewSource_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetInputId(sender, out var inputId) || !IsConnected
            || (!_isSimulation && (_atem is null || _mixEffect is null)))
        {
            return;
        }

        await RunControlAsync(
            _isSimulation ? null : () =>
            {
                var command = new PreviewInputCommand(_mixEffect!) { Source = inputId };
                return _atem!.SendCommandAsync(command);
            },
            () => _previewInput = inputId,
            $"Previewを{GetSourceLabel(inputId)}に設定しました。");
    }

    private async void CutButton_Click(object sender, RoutedEventArgs e)
    {
        if (!IsConnected || (!_isSimulation && (_atem is null || _mixEffect is null)))
        {
            return;
        }

        await RunControlAsync(
            _isSimulation ? null : () => _atem!.SendCommandAsync(new CutCommand(_mixEffect!)),
            _isSimulation ? SwapProgramAndPreview : null,
            "Cutを実行しました。");
    }

    private async void AutoButton_Click(object sender, RoutedEventArgs e)
    {
        if (!IsConnected || (!_isSimulation && (_atem is null || _mixEffect is null)))
        {
            return;
        }

        await RunControlAsync(
            _isSimulation ? null : () => _atem!.SendCommandAsync(new AutoTransitionCommand(_mixEffect!)),
            _isSimulation ? SwapProgramAndPreview : null,
            "Auto Transitionを実行しました。",
            simulationDelayMilliseconds: 900);
    }

    private async void PipButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSimulation)
        {
            var turnOn = !_simulationPipOn;
            await RunControlAsync(null, () => _simulationPipOn = turnOn,
                turnOn ? "PIPをオンにしました。" : "PIPをオフにしました。");
            return;
        }

        var keyer = PipKeyer;
        var atem = _atem;
        if (atem is null || keyer is null || keyer.KeyType != MixEffectKeyType.DigitalVideoEffect)
        {
            SetStatus("PIPを使うには、ATEMのアップストリームキー1をDVEに設定してください。", isError: true);
            UpdatePipUi();
            return;
        }

        var command = new MixEffectKeyOnAirCommand(keyer) { OnAir = !keyer.OnAir };
        await RunControlAsync(() => atem.SendCommandAsync(command), null, "PIPの切り替えを送信しました。");
    }

    private async Task RunControlAsync(
        Func<Task>? sendCommand,
        Action? onSuccess,
        string successMessage,
        int simulationDelayMilliseconds = 250)
    {
        if (_isBusy)
        {
            return;
        }

        SetBusy(true);
        try
        {
            if (_isSimulation)
            {
                SetStatus($"シミュレーション中: {successMessage}");
                await Task.Delay(simulationDelayMilliseconds);
            }
            else if (sendCommand is not null)
            {
                await sendCommand();
            }

            onSuccess?.Invoke();
            UpdateBusUi();
            SetStatus(_isSimulation ? $"シミュレーション完了: {successMessage}" : successMessage);
        }
        catch (Exception ex)
        {
            SetStatus($"操作に失敗しました: {ex.Message}", isError: true);
        }
        finally
        {
            SetBusy(false);
            if (_isClosing)
            {
                await CompletePendingCloseAsync();
            }
        }
    }

    private void SwapProgramAndPreview()
    {
        (_programInput, _previewInput) = (_previewInput, _programInput);
    }

    private static bool TryGetInputId(object sender, out ushort inputId)
    {
        inputId = 0;
        return sender is Button { Tag: string tag }
            && ushort.TryParse(tag, out inputId)
            && inputId is >= 1 and <= 4;
    }

    private void UpdateBusUi()
    {
        ProgramCurrentText.Text = !IsConnected ? "未接続" : GetSourceLabel(_programInput);
        PreviewCurrentText.Text = !IsConnected ? "未接続" : GetSourceLabel(_previewInput);

        for (var index = 0; index < 4; index++)
        {
            var source = (ushort)(index + 1);
            var label = GetSourceButtonLabel(source);
            _programButtons[index].Content = label;
            _previewButtons[index].Content = label;
            _programButtons[index].Background = source == _programInput
                ? new SolidColorBrush(Color.FromRgb(127, 35, 44))
                : new SolidColorBrush(Color.FromRgb(37, 46, 59));
            _previewButtons[index].Background = source == _previewInput
                ? new SolidColorBrush(Color.FromRgb(28, 105, 68))
                : new SolidColorBrush(Color.FromRgb(37, 46, 59));
        }

        UpdatePipUi();
    }

    private void UpdatePipUi()
    {
        var keyer = PipKeyer;
        var available = _isSimulation || (_atem is not null && keyer?.KeyType == MixEffectKeyType.DigitalVideoEffect);
        var on = _isSimulation ? _simulationPipOn : available && keyer!.OnAir;
        PipButton.Content = !available ? "PIP —" : on ? "PIP ON" : "PIP OFF";
        PipButton.Background = on
            ? new SolidColorBrush(Color.FromRgb(180, 35, 50))
            : new SolidColorBrush(Color.FromRgb(37, 46, 59));
        PipButton.IsEnabled = available && !_isBusy;
        PipButton.ToolTip = !IsConnected
            ? "接続またはシミュレーション開始後に使用できます。"
            : available
                ? "ピクチャーインピクチャーの表示・非表示を切り替えます。"
                : "ATEMのアップストリームキー1をDVEに設定してください。";
    }

    private string GetSourceButtonLabel(ushort source)
    {
        var defaultLabel = $"HDMI {source}";
        return _inputNames.TryGetValue(source, out var name) && name != defaultLabel
            ? $"{defaultLabel}\n{name}"
            : defaultLabel;
    }

    private string GetSourceLabel(ushort source)
    {
        var defaultLabel = $"HDMI {source}";
        return _inputNames.TryGetValue(source, out var name) && name != defaultLabel
            ? $"{defaultLabel} · {name}"
            : defaultLabel;
    }

    private void SetConnectionState(bool connected)
    {
        ConnectionIndicator.Fill = _isSimulation
            ? new SolidColorBrush(Color.FromRgb(245, 158, 11))
            : connected
            ? new SolidColorBrush(Color.FromRgb(34, 197, 94))
            : new SolidColorBrush(Color.FromRgb(102, 112, 133));
        ConnectionText.Text = _isSimulation ? "SIMULATION" : connected ? "接続済み" : "未接続";
        ConnectionText.Foreground = _isSimulation
            ? new SolidColorBrush(Color.FromRgb(251, 191, 36))
            : connected
            ? new SolidColorBrush(Color.FromRgb(134, 239, 172))
            : new SolidColorBrush(Color.FromRgb(154, 166, 181));
        UpdateControls();
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        UpdateControls();
    }

    private void UpdateControls()
    {
        var connected = IsConnected;
        HostTextBox.IsEnabled = !connected && SimulationModeCheckBox.IsChecked != true && !_isBusy;
        SimulationModeCheckBox.IsEnabled = !connected && !_isBusy;
        DiscoveryButton.IsEnabled = !connected && SimulationModeCheckBox.IsChecked != true && !_isBusy;
        DiscoveryResults.IsEnabled = DiscoveryButton.IsEnabled && DiscoveryResults.Items.Count > 0;
        ConnectButton.IsEnabled = !_isBusy;
        ConnectButton.Content = connected
            ? _isSimulation ? "シミュレーション終了" : "切断"
            : SimulationModeCheckBox.IsChecked == true ? "シミュレーション開始" : "接続";

        foreach (var button in _programButtons.Concat(_previewButtons))
        {
            button.IsEnabled = connected && !_isBusy;
        }

        CutButton.IsEnabled = connected && !_isBusy;
        AutoButton.IsEnabled = connected && !_isBusy;
        UpdatePipUi();
    }

    private void SetStatus(string message, bool isError = false)
    {
        StatusText.Text = message;
        StatusText.Foreground = isError
            ? new SolidColorBrush(Color.FromRgb(252, 165, 165))
            : new SolidColorBrush(Color.FromRgb(154, 166, 181));
    }

    private static async Task<string?> DisposeAfterFailureAsync(IAtemSwitcher atem)
    {
        try
        {
            await atem.DisposeAsync();
            return null;
        }
        catch (Exception ex)
        {
            return $"後処理にも失敗しました: {ex.Message}";
        }
    }

    private static string CombineError(string message, string? cleanupError) =>
        cleanupError is null ? message : $"{message} {cleanupError}";

    private async void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        if (_isBusy)
        {
            e.Cancel = true;
            _isClosing = true;
            _operationCancellation?.Cancel();
            return;
        }

        if (_atem is null)
        {
            return;
        }

        e.Cancel = true;
        _isClosing = true;
        _stateTimer.Stop();
        await CompletePendingCloseAsync();
    }

    private async Task CompletePendingCloseAsync()
    {
        try
        {
            if (_atem is not null)
            {
                await _atem.DisposeAsync();
            }
        }
        catch (Exception ex)
        {
            SetStatus($"終了時の切断でエラーが発生しました: {ex.Message}", isError: true);
        }
        finally
        {
            _atem = null;
            _mixEffect = null;
            _stateTimer.Stop();
            Close();
        }
    }
}
