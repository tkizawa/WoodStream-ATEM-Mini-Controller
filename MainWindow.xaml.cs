using System.Net;
using System.IO;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Threading;
using AtemSharp;
using AtemSharp.Commands.MixEffects;
using AtemSharp.Commands.MixEffects.Key;
using AtemSharp.Commands.MixEffects.Transition;
using AtemSharp.Commands.Streaming;
using AtemSharp.State.Info;
using AtemSharp.State.Streaming;
using AtemSharp.State.Video.InputChannel;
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
    private InputChannel[] _connectedInputs = [];
    private IAtemSwitcher? _atem;
    private MixEffect? _mixEffect;
    private CancellationTokenSource? _operationCancellation;
    private bool _isSimulation;
    private bool _simulationPipOn;
    private bool _simulationStreaming;
    private StreamingError _lastStreamingError;
    private ushort _programInput = 1;
    private ushort _previewInput = 2;
    private bool _isBusy;
    private bool _isClosing;
    private bool _settingsCanSave = true;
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
        LoadSettings();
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
            SetStatus(Text("InvalidAddress"), isError: true);
            return;
        }

        var candidate = new Library().CreateAtemSwitcher(address.ToString());
        SetBusy(true);
        SetStatus(Text("Connecting", address));

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            _operationCancellation = timeout;
            await candidate.ConnectAsync(timeout.Token);

            var mixEffect = candidate.State.Video.MixEffects.FirstOrDefault(effect => effect.Id == MixEffectId)
                ?? throw new InvalidOperationException(Text("MissingMixEffect"));

            _atem = candidate;
            _mixEffect = mixEffect;
            LoadConnectedState(candidate);
            _stateTimer.Start();
            SetConnectionState(true);
            SetStatus(Text("ConnectedTo", address));
        }
        catch (OperationCanceledException)
        {
            _atem = null;
            _mixEffect = null;
            var cleanupError = await DisposeAfterFailureAsync(candidate);
            SetStatus(CombineError(Text("ConnectionTimeout"), cleanupError), isError: true);
        }
        catch (Exception ex)
        {
            _atem = null;
            _mixEffect = null;
            var cleanupError = await DisposeAfterFailureAsync(candidate);
            SetStatus(CombineError(Text("ConnectionFailed", ex.Message), cleanupError), isError: true);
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
            SetStatus(Text("SimulationStopped"));
            return;
        }

        var atem = _atem;
        if (atem is null)
        {
            return;
        }

        SetBusy(true);
        SetStatus(Text("Disconnecting"));

        try
        {
            await atem.DisposeAsync();
            SetStatus(Text("DisconnectedStatus"));
        }
        catch (Exception ex)
        {
            SetStatus(Text("DisconnectFailed", ex.Message), isError: true);
        }
        finally
        {
            _stateTimer.Stop();
            _atem = null;
            _mixEffect = null;
            _lastStreamingError = StreamingError.None;
            _connectedInputs = [];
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
        _connectedInputs = atem.State.Video.Inputs.ToArray();
        UpdateInputNames();

        _programInput = _mixEffect!.ProgramInput;
        _previewInput = _mixEffect.PreviewInput;
        UpdateBusUi();
    }

    private bool UpdateInputNames()
    {
        var changed = false;
        foreach (var input in _connectedInputs)
        {
            var name = input.AreNamesDefault || string.IsNullOrWhiteSpace(input.ShortName)
                ? input.LongName
                : input.ShortName;

            if (!string.IsNullOrWhiteSpace(name))
            {
                if (!_inputNames.TryGetValue(input.InputId, out var currentName) || currentName != name)
                {
                    _inputNames[input.InputId] = name;
                    changed = true;
                }
            }
            else if (_inputNames.Remove(input.InputId))
            {
                changed = true;
            }
        }
        return changed;
    }

    private void StartSimulation()
    {
        _isSimulation = true;
        _programInput = 1;
        _previewInput = 2;
        _simulationPipOn = false;
        _simulationStreaming = false;
        _inputNames.Clear();
        _inputNames[1] = "Camera A";
        _inputNames[2] = "Camera B";
        _inputNames[3] = "Gameplay";
        _inputNames[4] = "Slides";
        UpdateBusUi();
        SetConnectionState(true);
        SetStatus(Text("SimulationActive"));
    }

    private void SimulationModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (IsConnected)
        {
            return;
        }

        UpdateControls();
        SetStatus(SimulationModeCheckBox.IsChecked == true
            ? Text("SimulationReady")
            : Text("InitialStatus"));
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

    private string Text(string key, params object[] args) =>
        string.Format((string)FindResource(key), args);

    private void RefreshSwitcherState()
    {
        if (_atem is null || _mixEffect is null)
        {
            return;
        }

        var programInput = _mixEffect.ProgramInput;
        var previewInput = _mixEffect.PreviewInput;
        var inputNamesChanged = UpdateInputNames();
        UpdatePipUi();
        UpdateStreamingUi();
        var streamingError = _atem.State.Streaming.Error;
        if (streamingError != StreamingError.None && streamingError != _lastStreamingError)
        {
            SetStatus(Text("StreamingError", streamingError), isError: true);
        }
        _lastStreamingError = streamingError;
        if (programInput == _programInput && previewInput == _previewInput && !inputNamesChanged)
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
            _isSimulation ? () => _programInput = inputId : null,
            Text(_isSimulation ? "ProgramChanged" : "ProgramSent", GetSourceLabel(inputId)));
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
            _isSimulation ? () => _previewInput = inputId : null,
            Text(_isSimulation ? "PreviewChanged" : "PreviewSent", GetSourceLabel(inputId)));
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
            Text("CutExecuted"));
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
            Text("AutoExecuted"),
            simulationDelayMilliseconds: 900);
    }

    private async void PipButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSimulation)
        {
            var simulationTurnOn = !_simulationPipOn;
            await RunControlAsync(null, () => _simulationPipOn = simulationTurnOn,
                Text(simulationTurnOn ? "PipOnStatus" : "PipOffStatus"));
            return;
        }

        var keyer = PipKeyer;
        var atem = _atem;
        if (atem is null || keyer is null || keyer.KeyType != MixEffectKeyType.DigitalVideoEffect)
        {
            SetStatus(Text("PipUnavailable"), isError: true);
            UpdatePipUi();
            return;
        }

        var command = new MixEffectKeyOnAirCommand(keyer) { OnAir = !keyer.OnAir };
        await RunControlAsync(() => atem.SendCommandAsync(command), null, Text("PipSent"));
    }

    private async void OnAirButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSimulation)
        {
            var simulationTurnOn = !_simulationStreaming;
            await RunControlAsync(null, () => _simulationStreaming = simulationTurnOn,
                Text(simulationTurnOn ? "OnAirOnStatus" : "OnAirOffStatus"));
            return;
        }

        var atem = _atem;
        if (atem is null || !SupportsStreaming(atem))
        {
            SetStatus(Text("StreamingUnavailable"), isError: true);
            UpdateStreamingUi();
            return;
        }

        var status = atem.State.Streaming.Status;
        if (status is not (StreamingStatus.Idle or StreamingStatus.Streaming))
        {
            SetStatus(Text("StreamingInProgress"), isError: true);
            return;
        }

        var turnOn = status == StreamingStatus.Idle;
        var command = new StreamingStatusCommand(atem.State) { IsStreaming = turnOn };
        await RunControlAsync(() => atem.SendCommandAsync(command), null,
            Text(turnOn ? "StreamingStartSent" : "StreamingStopSent"));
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
                SetStatus(Text("Simulating", successMessage));
                await Task.Delay(simulationDelayMilliseconds);
            }
            else if (sendCommand is not null)
            {
                await sendCommand();
            }

            onSuccess?.Invoke();
            UpdateBusUi();
            SetStatus(_isSimulation ? Text("SimulationDone", successMessage) : successMessage);
        }
        catch (Exception ex)
        {
            SetStatus(Text("OperationFailed", ex.Message), isError: true);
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
        ProgramCurrentText.Text = !IsConnected ? Text("Disconnected") : GetSourceLabel(_programInput);
        PreviewCurrentText.Text = !IsConnected ? Text("Disconnected") : GetSourceLabel(_previewInput);

        for (var index = 0; index < 4; index++)
        {
            var source = (ushort)(index + 1);
            var label = GetSourceButtonLabel(source);
            _programButtons[index].Content = label;
            _previewButtons[index].Content = label;
            _programButtons[index].SetResourceReference(Control.BackgroundProperty,
                source == _programInput ? "ProgramSelectedBrush" : "SourceBrush");
            _previewButtons[index].SetResourceReference(Control.BackgroundProperty,
                source == _previewInput ? "PreviewSelectedBrush" : "SourceBrush");
        }

        UpdatePipUi();
        UpdateStreamingUi();
    }

    private void UpdatePipUi()
    {
        var keyer = PipKeyer;
        var available = _isSimulation || (_atem is not null && keyer?.KeyType == MixEffectKeyType.DigitalVideoEffect);
        var on = _isSimulation ? _simulationPipOn : available && keyer!.OnAir;
        PipButton.Content = !available ? "PIP —" : on ? "PIP ON" : "PIP OFF";
        PipButton.SetResourceReference(Control.BackgroundProperty, on ? "PipOnBrush" : "PipOffBrush");
        PipButton.IsEnabled = available && !_isBusy;
        PipButton.ToolTip = !IsConnected
            ? Text("PipDisconnectedTip")
            : available
                ? Text("PipAvailableTip")
                : Text("PipUnavailableTip");
    }

    private static bool SupportsStreaming(IAtemSwitcher atem) =>
        atem.State.Info.Model is Model.MiniPro or Model.MiniProISO or Model.MiniExtreme or Model.MiniExtremeISO;

    private void UpdateStreamingUi()
    {
        var available = _isSimulation || (_atem is not null && SupportsStreaming(_atem));
        var status = _isSimulation
            ? (_simulationStreaming ? StreamingStatus.Streaming : StreamingStatus.Idle)
            : _atem?.State.Streaming.Status;
        var on = available && status == StreamingStatus.Streaming;
        var ready = status is StreamingStatus.Idle or StreamingStatus.Streaming;
        OnAirButton.Content = !available ? "ON AIR —" : status switch
        {
            StreamingStatus.Idle => "ON AIR OFF",
            StreamingStatus.Connecting => Text("StreamingConnecting"),
            StreamingStatus.Streaming => "ON AIR ON",
            StreamingStatus.Stopping => Text("StreamingStopping"),
            _ => "ON AIR —"
        };
        OnAirButton.SetResourceReference(Control.BackgroundProperty, on ? "PipOnBrush" : "PipOffBrush");
        OnAirButton.IsEnabled = available && ready && !_isBusy;
        OnAirButton.ToolTip = !IsConnected
            ? Text("StreamingDisconnectedTip")
            : available
                ? Text("OnAirAvailableTip")
                : Text("StreamingUnavailable");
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
        ConnectionIndicator.SetResourceReference(Shape.FillProperty, _isSimulation
            ? "SimulationIndicatorBrush" : connected ? "ConnectedIndicatorBrush" : "InactiveIndicatorBrush");
        ConnectionText.Text = _isSimulation ? Text("Simulation") : Text(connected ? "Connected" : "Disconnected");
        ConnectionText.SetResourceReference(TextBlock.ForegroundProperty, _isSimulation
            ? "SimulationTextBrush" : connected ? "ConnectedTextBrush" : "MutedBrush");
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
            ? Text(_isSimulation ? "SimulationStop" : "Disconnect")
            : Text(SimulationModeCheckBox.IsChecked == true ? "SimulationStart" : "Connect");

        foreach (var button in _programButtons.Concat(_previewButtons))
        {
            button.IsEnabled = connected && !_isBusy;
        }

        CutButton.IsEnabled = connected && !_isBusy;
        AutoButton.IsEnabled = connected && !_isBusy;
        UpdatePipUi();
        UpdateStreamingUi();
    }

    private void SetStatus(string message, bool isError = false)
    {
        StatusText.Text = message;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, isError ? "ErrorBrush" : "MutedBrush");
    }

    private async Task<string?> DisposeAfterFailureAsync(IAtemSwitcher atem)
    {
        try
        {
            await atem.DisposeAsync();
            return null;
        }
        catch (Exception ex)
        {
            return Text("CleanupFailed", ex.Message);
        }
    }

    private static string CombineError(string message, string? cleanupError) =>
        cleanupError is null ? message : $"{message} {cleanupError}";

    private async void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_isClosing)
        {
            SaveSettings();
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
            SaveSettings();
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
            MessageBox.Show(this, Text("ClosingDisconnectFailed", ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _atem = null;
            _mixEffect = null;
            _stateTimer.Stop();
            Close();
        }
    }

    private void LoadSettings()
    {
        try
        {
            var settings = SettingsStore.Load();
            if (settings is null)
            {
                return;
            }

            HostTextBox.Text = settings.IpAddress;
            SimulationModeCheckBox.IsChecked = settings.SimulationMode;
            Width = settings.Width;
            Height = settings.Height;

            var visibleArea = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (visibleArea.Contains(new Point(settings.Left + Math.Min(settings.Width / 2, 200), settings.Top + 15)))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = settings.Left;
                Top = settings.Top;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            if (settings.Maximized)
            {
                WindowState = WindowState.Maximized;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or DecoderFallbackException or NotSupportedException or SecurityException)
        {
            _settingsCanSave = false;
            MessageBox.Show(this, Text("SettingsLoadFailed", ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SaveSettings()
    {
        if (!_settingsCanSave)
        {
            return;
        }

        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        try
        {
            SettingsStore.Save(new AppSettings
            {
                IpAddress = HostTextBox.Text,
                SimulationMode = SimulationModeCheckBox.IsChecked == true,
                Left = bounds.Left,
                Top = bounds.Top,
                Width = bounds.Width,
                Height = bounds.Height,
                Maximized = WindowState == WindowState.Maximized
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or SecurityException)
        {
            MessageBox.Show(this, Text("SettingsSaveFailed", ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
