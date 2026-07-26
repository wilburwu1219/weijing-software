using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.Views
{
    public partial class QuickSendPage : UserControl, IRefreshable
    {
        private readonly KnxService _knx;
        private readonly LogService _logger;
        private readonly ObservableCollection<QuickSendHistory> _history = new();

        private static readonly string[] _colKeys =
        {
            "Col.Time", "Col.GroupAddress", "Col.DptType", "Col.Value",
            "Col.MessageType", "Col.Priority", "Col.Result"
        };

        public QuickSendPage(KnxService knx, LogService logger)
        {
            _knx = knx;
            _logger = logger;

            InitializeComponent();

            dgHistory.ItemsSource = _history;

            cmbDpt.Items.Add("DPT 1.001 (Switch)");
            cmbDpt.Items.Add("DPT 5.001 (Percent)");
            cmbDpt.Items.Add("DPT 9.001 (Temperature)");
            cmbDpt.Items.Add("DPT 232.600 (RGB)");
            cmbDpt.SelectedIndex = 0;

            cmbMsgType.Items.Add("Write");
            cmbMsgType.Items.Add("Read");
            cmbMsgType.Items.Add("Response");
            cmbMsgType.SelectedIndex = 0;

            cmbPriority.Items.Add("Low");
            cmbPriority.Items.Add("High");
            cmbPriority.Items.Add("Alarm");
            cmbPriority.Items.Add("System");
            cmbPriority.SelectedIndex = 0;

            RefreshColumnHeaders();
        }

        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            if (!_knx.IsConnected)
            {
                _logger.Log(LogCategory.System, LogLevel.Warning, Loc.Get("Log.Warn.ConnectFirstShort"));
                return;
            }

            string ga = txtGa.Text.Trim();
            string dpt = cmbDpt.SelectedItem?.ToString() ?? "";
            string value = txtValue.Text.Trim();
            string msgType = cmbMsgType.SelectedItem?.ToString() ?? "Write";
            string priority = cmbPriority.SelectedItem?.ToString() ?? "Low";

            bool success = false;
            try
            {
                success = msgType switch
                {
                    "Write" => await _knx.WriteGroupValue(ga, value, dpt, priority),
                    "Read" => await _knx.RequestGroupValue(ga, priority),
                    "Response" => await _knx.RespondGroupValue(ga, value, dpt, priority),
                    _ => await _knx.WriteGroupValue(ga, value, dpt, priority)
                };
            }
            catch (Exception ex)
            {
                _logger.Log(LogCategory.System, LogLevel.Error,
                    Loc.GetText("Log.Error.QuickSendException", ex.Message));
            }

            _history.Insert(0, new QuickSendHistory
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                GroupAddress = ga,
                DptType = dpt,
                Value = value,
                MessageType = msgType,
                Priority = priority,
                Result = success ? Loc.Get("Result.Success") : Loc.Get("Result.Fail")
            });

            if (_history.Count > 20) _history.RemoveAt(_history.Count - 1);
        }

        private async void DgHistory_DoubleClick(object sender, RoutedEventArgs e)
        {
            if (dgHistory.SelectedItem is not QuickSendHistory item) return;
            if (!_knx.IsConnected) return;

            try
            {
                switch (item.MessageType)
                {
                    case "Write":
                        await _knx.WriteGroupValue(item.GroupAddress, item.Value, item.DptType, item.Priority);
                        break;
                    case "Read":
                        await _knx.RequestGroupValue(item.GroupAddress, item.Priority);
                        break;
                    case "Response":
                        await _knx.RespondGroupValue(item.GroupAddress, item.Value, item.DptType, item.Priority);
                        break;
                }
            }
            catch { }
        }

        public void RefreshLanguage()
        {
            RefreshColumnHeaders();
        }

        private void RefreshColumnHeaders()
        {
            if (dgHistory.Columns.Count == 0) return;
            for (int i = 0; i < dgHistory.Columns.Count && i < _colKeys.Length; i++)
                dgHistory.Columns[i].Header = Loc.Get(_colKeys[i]);
        }
    }

    public class QuickSendHistory
    {
        public string Timestamp { get; set; } = "";
        public string GroupAddress { get; set; } = "";
        public string DptType { get; set; } = "";
        public string Value { get; set; } = "";
        public string MessageType { get; set; } = "Write";
        public string Priority { get; set; } = "Low";
        public string Result { get; set; } = "";
    }
}
