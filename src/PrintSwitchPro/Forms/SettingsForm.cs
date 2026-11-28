using System.Diagnostics;
using System.Reflection;
using PrintSwitchPro.Core.Localization;
using PrintSwitchPro.Core.Models;
using PrintSwitchPro.Core.Update;

namespace PrintSwitchPro.Forms;

internal sealed class SettingsForm : Form
{
    private readonly AppSettings _settings;
    private readonly UpdateService _updater;
    private readonly Action<AppSettings> _onSaved;
    private UiStrings _ui;
    private bool _updatingLanguageUi;

    private readonly ComboBox _language = new();
    private readonly CheckBox _autostart = new();
    private readonly CheckBox _minimize = new();
    private readonly CheckBox _autoCheck = new();
    private readonly Label _versionLabel = new();
    private readonly Label _updateStatus = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _check = new();
    private readonly Button _download = new();
    private readonly Button _install = new();
    private readonly Button _save = new();
    private readonly Button _cancel = new();
    private readonly Label _langLabel = new();
    private readonly Label _updatesLabel = new();
    private readonly Label _updatesHint = new();

    private string? _availableVersion;
    private string? _downloadedVersion;
    private bool _checking;
    private bool _downloading;

    public SettingsForm(AppSettings settings, UpdateService updater, Action<AppSettings> onSaved)
    {
        _settings = settings;
        _updater = updater;
        _onSaved = onSaved;
        _ui = new UiStrings(settings.Language);

        Text = _ui.Settings;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 460);
        AutoScaleMode = AutoScaleMode.Dpi;
        Padding = new Padding(16);

        _language.DropDownStyle = ComboBoxStyle.DropDownList;
        _language.Items.AddRange([_ui.German, _ui.English]);
        _language.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingLanguageUi || _language.SelectedIndex < 0)
            {
                return;
            }

            _ui = new UiStrings(_language.SelectedIndex == 1 ? "en" : "de");
            ApplyLanguage();
        };

        _autostart.Checked = settings.AutoStart;
        _minimize.Checked = settings.MinimizeOnStartup;
        _autoCheck.Checked = settings.AutoCheckUpdates;

        _progress.Minimum = 0;
        _progress.Maximum = 100;
        _progress.Visible = false;

        ConfigureActionButton(_check);
        ConfigureActionButton(_download);
        ConfigureActionButton(_install);
        ConfigureActionButton(_save);
        ConfigureActionButton(_cancel);

        _check.Click += async (_, _) => await CheckAsync();
        _download.Click += async (_, _) => await DownloadAsync();
        _install.Click += (_, _) => Install();
        _save.Click += (_, _) => SaveAndClose();
        _cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        _updater.StatusChanged += OnUpdateStatus;

        BuildLayout();
        ApplyLanguage();
        // Set index after ApplyLanguage to avoid recursive SelectedIndexChanged during layout.
        _updatingLanguageUi = true;
        _language.SelectedIndex = settings.Language == "en" ? 1 : 0;
        _updatingLanguageUi = false;
        RefreshUpdateButtons();

        FormClosed += (_, _) => _updater.StatusChanged -= OnUpdateStatus;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            AutoSize = false,
            Padding = new Padding(0, 0, 0, 8),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        void AddRow(Control control, int height = 28)
        {
            var row = root.RowCount++;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            root.Controls.Add(control, 0, row);
            control.Dock = DockStyle.Fill;
        }

        AddRow(_langLabel, 22);
        AddRow(_language, 28);
        AddRow(_autostart, 28);
        AddRow(_minimize, 28);
        AddRow(_updatesLabel, 22);
        AddRow(_versionLabel, 22);
        AddRow(_updatesHint, 36);
        AddRow(_autoCheck, 28);

        var updateButtons = new FlowLayoutPanel
        {
            AutoSize = false,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0),
            Margin = new Padding(0),
        };
        updateButtons.Controls.Add(_check);
        updateButtons.Controls.Add(_download);
        updateButtons.Controls.Add(_install);
        AddRow(updateButtons, 48);
        AddRow(_progress, 22);
        AddRow(_updateStatus, 40);

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 44,
            Padding = new Padding(0, 8, 0, 0),
        };
        footer.Controls.Add(_cancel);
        footer.Controls.Add(_save);

        Controls.Add(root);
        Controls.Add(footer);
        AcceptButton = _save;
        CancelButton = _cancel;
    }

    private void ApplyLanguage()
    {
        if (_updatingLanguageUi)
        {
            return;
        }

        _updatingLanguageUi = true;
        try
        {
            Text = _ui.Settings;
            _langLabel.Text = _ui.LanguageLabel;
            _autostart.Text = _ui.Autostart;
            _minimize.Text = _ui.MinimizeOnStartup;
            _autoCheck.Text = _ui.AutoCheckUpdates;
            _updatesLabel.Text = _ui.UpdatesSection;
            _updatesHint.Text = _ui.UpdatesHint;
            _versionLabel.Text = _ui.CurrentVersion(GetAppVersion());
            _check.Text = _ui.CheckForUpdates;
            _download.Text = _ui.Download;
            _install.Text = _ui.InstallNow;
            _save.Text = _ui.Save;
            _cancel.Text = _ui.Cancel;
            // Re-measure after text change so long DE/EN labels are not clipped.
            foreach (var button in new[] { _check, _download, _install, _save, _cancel })
            {
                button.AutoSize = false;
                button.AutoSize = true;
            }

            var selected = _language.SelectedIndex;
            _language.Items.Clear();
            _language.Items.AddRange([_ui.German, _ui.English]);
            if (_language.Items.Count > 0)
            {
                _language.SelectedIndex = selected is 0 or 1 ? selected : 0;
            }
        }
        finally
        {
            _updatingLanguageUi = false;
        }
    }

    private static void ConfigureActionButton(Button button)
    {
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.AutoEllipsis = false;
        button.UseCompatibleTextRendering = false;
        button.Padding = new Padding(12, 4, 12, 4);
        button.Margin = new Padding(0, 0, 8, 0);
        button.MinimumSize = new Size(96, 32);
    }

    private static string GetAppVersion()
        => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "3.0.0";

    private void OnUpdateStatus(UpdateStatus status)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(() => OnUpdateStatus(status));
            }
            catch (ObjectDisposedException)
            {
                // ignore
            }

            return;
        }

        switch (status)
        {
            case UpdateStatus.Checking:
                _checking = true;
                _updateStatus.Text = _ui.SearchingUpdates;
                break;
            case UpdateStatus.UpdateAvailable(var version):
                _checking = false;
                _availableVersion = version;
                _downloadedVersion = null;
                _updateStatus.Text = _ui.UpdateAvailable(version);
                break;
            case UpdateStatus.UpdateNotAvailable:
                _checking = false;
                _availableVersion = null;
                _updateStatus.Text = _ui.UpToDate;
                break;
            case UpdateStatus.DownloadProgress(var percent):
                _downloading = true;
                _progress.Visible = true;
                _progress.Value = Math.Clamp(percent, 0, 100);
                _updateStatus.Text = _ui.DownloadProgress(percent);
                break;
            case UpdateStatus.UpdateDownloaded(var version):
                _checking = false;
                _downloading = false;
                _progress.Visible = true;
                _progress.Value = 100;
                _availableVersion = version;
                _downloadedVersion = version;
                _updateStatus.Text = _ui.UpdateReady(version);
                break;
            case UpdateStatus.Installing:
                _updateStatus.Text = _ui.Installing;
                break;
            case UpdateStatus.Error(var message):
                _checking = false;
                _downloading = false;
                _updateStatus.Text = message;
                break;
        }

        RefreshUpdateButtons();
    }

    private void RefreshUpdateButtons()
    {
        _check.Enabled = !_checking && !_downloading;
        _download.Visible = !string.IsNullOrEmpty(_availableVersion) && string.IsNullOrEmpty(_downloadedVersion);
        _download.Enabled = _download.Visible && !_downloading;
        _install.Visible = !string.IsNullOrEmpty(_downloadedVersion);
        _install.Enabled = _install.Visible;
    }

    private async Task CheckAsync()
    {
        try
        {
            _checking = true;
            _updateStatus.Text = _ui.SearchingUpdates;
            RefreshUpdateButtons();
            await _updater.CheckForUpdatesAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _checking = false;
            _updateStatus.Text = ex.Message;
            RefreshUpdateButtons();
        }
    }

    private async Task DownloadAsync()
    {
        try
        {
            _downloading = true;
            _progress.Visible = true;
            _progress.Value = 0;
            _updateStatus.Text = _ui.DownloadProgress(0);
            RefreshUpdateButtons();
            await _updater.DownloadUpdateAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _downloading = false;
            _updateStatus.Text = ex.Message;
            RefreshUpdateButtons();
        }
    }

    private void Install()
    {
        if (!_updater.TryBeginInstall(out var path, out _))
        {
            return;
        }

        MessageBox.Show(this, _ui.InstallConfirmMessage, _ui.InstallConfirmTitle,
            MessageBoxButtons.OK, MessageBoxIcon.Information);

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
            });
            Application.Exit();
        }
        catch (Exception ex)
        {
            _updater.ResetInstallLock();
            _updateStatus.Text = ex.Message;
        }
    }

    private void SaveAndClose()
    {
        try
        {
            _settings.Language = _language.SelectedIndex == 1 ? "en" : "de";
            _settings.AutoStart = _autostart.Checked;
            _settings.MinimizeOnStartup = _minimize.Checked;
            _settings.AutoCheckUpdates = _autoCheck.Checked;
            _onSaved(_settings);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, _ui.Settings, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
