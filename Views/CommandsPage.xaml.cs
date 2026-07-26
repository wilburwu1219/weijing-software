using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace KnxDebugger.Views
{
    public partial class CommandsPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly ExecutionEngine _engine;
        private readonly LogService _logger;
        private readonly ObservableCollection<CommandItem> _commands = new();

        private static readonly string[] _colKeys =
        {
            "Col.Enabled", "Col.Index", "Col.GroupAddress", "Col.DptType",
            "Col.Value", "Col.MessageType", "Col.Priority", "Col.Interval"
        };

        public CommandsPage(KnxService knx, ExecutionEngine engine, LogService logger)
        {
            _knx = knx;
            _engine = engine;
            _logger = logger;

            InitializeComponent();

            dgCommands.ItemsSource = _commands;

            cmbExecMode.Items.Add(Loc.Get("Mode.Forward"));
            cmbExecMode.Items.Add(Loc.Get("Mode.Reverse"));
            cmbExecMode.Items.Add(Loc.Get("Mode.Random"));
            cmbExecMode.Items.Add(Loc.Get("Mode.Timed"));
            cmbExecMode.SelectedIndex = 0;

            _engine.StatusChanged += OnEngineStatusChanged;

            LoadCommands();
            RefreshColumnHeaders();
        }

        // ===================== 指令管理 ====================

        private void BtnAddCommand_Click(object sender, RoutedEventArgs e)
        {
            if (_commands.Count >= 50)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.MaxCommands"));
                return;
            }
            _commands.Add(new CommandItem { Index = _commands.Count + 1 });
            SaveCommands();
        }

        private void BtnDeleteCommand_Click(object sender, RoutedEventArgs e)
        {
            if (dgCommands.SelectedItems.Count == 0)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.NoSelection"));
                return;
            }
            var toRemove = dgCommands.SelectedItems.Cast<CommandItem>().ToList();
            foreach (var cmd in toRemove)
                _commands.Remove(cmd);
            for (int i = 0; i < _commands.Count; i++)
                _commands[i].Index = i + 1;
            dgCommands.Items.Refresh();
            SaveCommands();
        }

        private void BtnEnableAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var cmd in _commands) cmd.Enabled = true;
            dgCommands.Items.Refresh();
            SaveCommands();
        }

        private void BtnDisableAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (var cmd in _commands) cmd.Enabled = false;
            dgCommands.Items.Refresh();
            SaveCommands();
        }

        private void BtnImportCommands_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = Loc.Get("Filter.Json") };
            if (dlg.ShowDialog() == true)
            {
                try
                {
                    string json = File.ReadAllText(dlg.FileName, System.Text.Encoding.UTF8);
                    var imported = JsonConvert.DeserializeObject<List<CommandItem>>(json);
                    if (imported != null)
                    {
                        _commands.Clear();
                        foreach (var cmd in imported)
                        {
                            cmd.Index = _commands.Count + 1;
                            _commands.Add(cmd);
                        }
                        _logger.Log(LogCategory.System, LogLevel.Info,
                            Loc.GetText("Log.System.Imported", imported.Count));
                    }
                }
                catch (Exception ex)
                {
                    _logger.Log(LogCategory.System, LogLevel.Error,
                        Loc.GetText("Log.Error.ImportFailed", ex.Message));
                }
            }
        }

        private void BtnExportCommands_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog { Filter = Loc.Get("Filter.Json"), FileName = "commands.json" };
            if (dlg.ShowDialog() == true)
            {
                string json = JsonConvert.SerializeObject(_commands.ToList(), Formatting.Indented);
                File.WriteAllText(dlg.FileName, json, System.Text.Encoding.UTF8);
                _logger.Log(LogCategory.System, LogLevel.Info,
                    Loc.GetText("Log.System.ExportCommands", dlg.FileName));
            }
        }

        // ===================== 执行控制 ====================

        private void BtnStartExec_Click(object sender, RoutedEventArgs e)
        {
            var enabled = _commands.Where(c => c.Enabled).ToList();
            if (enabled.Count == 0)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.NoEnabledCommands"));
                return;
            }

            ExecutionMode mode = cmbExecMode.SelectedIndex switch
            {
                0 => ExecutionMode.Forward,
                1 => ExecutionMode.Reverse,
                2 => ExecutionMode.Random,
                3 => ExecutionMode.Timed,
                _ => ExecutionMode.Forward
            };

            TimeSpan? scheduledTime = null;
            int globalInterval = 0;
            if (mode == ExecutionMode.Timed)
            {
                if (!TimeSpan.TryParse(txtScheduledTime.Text, out var ts))
                {
                    _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.TimeFormatError"));
                    return;
                }
                scheduledTime = ts;
            }
            int.TryParse(txtGlobalInterval.Text, out globalInterval);

            _engine.Start(mode, _commands.ToList(), scheduledTime, globalInterval);
        }

        private void BtnStopExec_Click(object sender, RoutedEventArgs e)
        {
            _engine.Stop();
        }

        private void OnEngineStatusChanged(EngineStatus status)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                btnStartExec.IsEnabled = !status.IsRunning;
                btnStopExec.IsEnabled = status.IsRunning;
                txtExecStatus.Text = status.IsRunning
                    ? $"{Loc.Get("Cmd.Sent")} {status.TotalSent} / {Loc.Get("Col.Index")} {status.CurrentIndex}"
                    : Loc.Get("Status.Stopped");
            }));
        }

        // ===================== 持久化 ====================

        private void SaveCommands()
        {
            try
            {
                string dir = ConfigPaths.ConfigDir;
                Directory.CreateDirectory(dir);
                string json = JsonConvert.SerializeObject(_commands.ToList(), Formatting.Indented);
                File.WriteAllText(Path.Combine(dir, "commands.json"), json, System.Text.Encoding.UTF8);
            }
            catch { }
        }

        private void LoadCommands()
        {
            try
            {
                string path = ConfigPaths.CommandsJson;
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, System.Text.Encoding.UTF8);
                    var loaded = JsonConvert.DeserializeObject<List<CommandItem>>(json);
                    if (loaded != null)
                    {
                        _commands.Clear();
                        foreach (var cmd in loaded)
                        {
                            cmd.Index = _commands.Count + 1;
                            _commands.Add(cmd);
                        }
                    }
                }
            }
            catch { }
        }

        // ===================== IRefreshable ====================

        public void RefreshLanguage()
        {
            cmbExecMode.Items.Clear();
            cmbExecMode.Items.Add(Loc.Get("Mode.Forward"));
            cmbExecMode.Items.Add(Loc.Get("Mode.Reverse"));
            cmbExecMode.Items.Add(Loc.Get("Mode.Random"));
            cmbExecMode.Items.Add(Loc.Get("Mode.Timed"));
            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgCommands.Columns.Count == 0) return;
            for (int i = 0; i < dgCommands.Columns.Count && i < _colKeys.Length; i++)
                dgCommands.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }
}
