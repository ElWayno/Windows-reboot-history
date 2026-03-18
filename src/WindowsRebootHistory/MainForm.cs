using System.ComponentModel;
using System.Text;

namespace WindowsRebootHistory;

internal sealed class MainForm : Form
{
    private static readonly string[] EventTypeOptions =
    [
        "All events",
        "Boot",
        "Shutdown",
        "Restart",
        "Unexpected shutdown"
    ];

    private readonly TreeView _historyTree = new();
    private readonly Button _refreshButton = new();
    private readonly Button _exportButton = new();
    private readonly Button _clearFiltersButton = new();
    private readonly Label _statusLabel = new();
    private readonly ComboBox _eventTypeFilter = new();
    private readonly CheckBox _fromDateEnabledCheckBox = new();
    private readonly CheckBox _toDateEnabledCheckBox = new();
    private readonly DateTimePicker _fromDatePicker = new();
    private readonly DateTimePicker _toDatePicker = new();
    private readonly TextBox _detailsTextBox = new();
    private readonly EventHistoryService _historyService = new();
    private List<HistoryEventGroup> _allGroups = [];

    public MainForm()
    {
        Text = "Windows Reboot History";
        MinimumSize = new Size(980, 560);
        StartPosition = FormStartPosition.CenterScreen;

        BuildLayout();
        Shown += async (_, _) => await RefreshHistoryAsync();
    }

    private void BuildLayout()
    {
        var headerLabel = new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            Text = "Boot / shutdown / restart history"
        };

        var descriptionLabel = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(780, 0),
            Text = "Reads the Windows System event log and shows the latest boot, shutdown, restart, and unexpected shutdown events."
        };

        _refreshButton.Text = "Refresh";
        _refreshButton.AutoSize = true;
        _refreshButton.Click += async (_, _) => await RefreshHistoryAsync();

        _exportButton.Text = "Export CSV";
        _exportButton.AutoSize = true;
        _exportButton.Click += (_, _) => ExportCsv();

        _clearFiltersButton.Text = "Clear filters";
        _clearFiltersButton.AutoSize = true;
        _clearFiltersButton.Click += (_, _) => ClearFilters();

        _statusLabel.AutoSize = true;
        _statusLabel.Text = "Ready";

        _eventTypeFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        _eventTypeFilter.Width = 170;
        _eventTypeFilter.Items.AddRange(EventTypeOptions);
        _eventTypeFilter.SelectedIndex = 0;
        _eventTypeFilter.SelectedIndexChanged += (_, _) => ApplyFilters();

        _fromDateEnabledCheckBox.AutoSize = true;
        _fromDateEnabledCheckBox.Text = "From";
        _fromDateEnabledCheckBox.CheckedChanged += (_, _) => ApplyFilters();

        _toDateEnabledCheckBox.AutoSize = true;
        _toDateEnabledCheckBox.Text = "To";
        _toDateEnabledCheckBox.CheckedChanged += (_, _) => ApplyFilters();

        _fromDatePicker.Format = DateTimePickerFormat.Short;
        _fromDatePicker.Width = 120;
        _fromDatePicker.Enabled = false;
        _fromDatePicker.ValueChanged += (_, _) => ApplyFilters();

        _toDatePicker.Format = DateTimePickerFormat.Short;
        _toDatePicker.Width = 120;
        _toDatePicker.Enabled = false;
        _toDatePicker.ValueChanged += (_, _) => ApplyFilters();

        _fromDateEnabledCheckBox.CheckedChanged += (_, _) => _fromDatePicker.Enabled = _fromDateEnabledCheckBox.Checked;
        _toDateEnabledCheckBox.CheckedChanged += (_, _) => _toDatePicker.Enabled = _toDateEnabledCheckBox.Checked;

        var toolbar = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 12, 0, 12)
        };
        toolbar.Controls.Add(_refreshButton);
        toolbar.Controls.Add(_exportButton);
        toolbar.Controls.Add(_clearFiltersButton);

        var filterPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 0, 0, 12)
        };
        filterPanel.Controls.Add(new Label
        {
            AutoSize = true,
            Margin = new Padding(0, 8, 6, 0),
            Text = "Type"
        });
        filterPanel.Controls.Add(_eventTypeFilter);
        filterPanel.Controls.Add(_fromDateEnabledCheckBox);
        filterPanel.Controls.Add(_fromDatePicker);
        filterPanel.Controls.Add(_toDateEnabledCheckBox);
        filterPanel.Controls.Add(_toDatePicker);

        _historyTree.Dock = DockStyle.Fill;
        _historyTree.Font = new Font("Consolas", 10);
        _historyTree.HideSelection = false;
        _historyTree.FullRowSelect = true;
        _historyTree.AfterSelect += (_, _) => UpdateDetailsPane();

        var detailsLabel = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = new Padding(0, 0, 0, 6),
            Text = "Selected item"
        };

        _detailsTextBox.Dock = DockStyle.Fill;
        _detailsTextBox.Multiline = true;
        _detailsTextBox.ReadOnly = true;
        _detailsTextBox.ScrollBars = ScrollBars.Vertical;
        _detailsTextBox.WordWrap = false;
        _detailsTextBox.Font = new Font("Consolas", 10);

        var detailsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(12, 8, 12, 12)
        };
        detailsPanel.Controls.Add(_detailsTextBox);
        detailsPanel.Controls.Add(detailsLabel);

        var splitContainer = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 340,
            Panel2MinSize = 150
        };
        splitContainer.Panel1.Controls.Add(_historyTree);
        splitContainer.Panel2.Controls.Add(detailsPanel);

        var topPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            Padding = new Padding(12)
        };
        topPanel.Controls.Add(headerLabel);
        topPanel.Controls.Add(descriptionLabel);
        topPanel.Controls.Add(toolbar);
        topPanel.Controls.Add(filterPanel);
        topPanel.Controls.Add(_statusLabel);

        Controls.Add(splitContainer);
        Controls.Add(topPanel);
    }

    private async Task RefreshHistoryAsync()
    {
        try
        {
            SetBusy(true, "Reading Windows event logs...");

            var groups = await Task.Run(() => _historyService.GetHistoryGroups());
            _allGroups = groups.ToList();
            InitializeDateFilters();
            ApplyFilters();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Failed to read event logs.";
            _detailsTextBox.Clear();
            MessageBox.Show(
                this,
                ex.Message,
                "Windows Reboot History",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false, _statusLabel.Text);
        }
    }

    private void SetBusy(bool isBusy, string statusText)
    {
        UseWaitCursor = isBusy;
        _refreshButton.Enabled = !isBusy;
        _exportButton.Enabled = !isBusy;
        _clearFiltersButton.Enabled = !isBusy;
        _eventTypeFilter.Enabled = !isBusy;
        _fromDateEnabledCheckBox.Enabled = !isBusy;
        _toDateEnabledCheckBox.Enabled = !isBusy;
        _historyTree.Enabled = !isBusy;
        _fromDatePicker.Enabled = !isBusy && _fromDateEnabledCheckBox.Checked;
        _toDatePicker.Enabled = !isBusy && _toDateEnabledCheckBox.Checked;
        _statusLabel.Text = statusText;
    }

    private void InitializeDateFilters()
    {
        if (_allGroups.Count == 0)
        {
            return;
        }

        var oldest = _allGroups.Min(item => item.Timestamp).Date;
        var newest = _allGroups.Max(item => item.Timestamp).Date;

        _fromDatePicker.MinDate = oldest;
        _fromDatePicker.MaxDate = newest;
        _toDatePicker.MinDate = oldest;
        _toDatePicker.MaxDate = newest;

        if (!_fromDateEnabledCheckBox.Checked)
        {
            _fromDatePicker.Value = oldest;
        }

        if (!_toDateEnabledCheckBox.Checked)
        {
            _toDatePicker.Value = newest;
        }
    }

    private void ClearFilters()
    {
        _eventTypeFilter.SelectedIndex = 0;
        _fromDateEnabledCheckBox.Checked = false;
        _toDateEnabledCheckBox.Checked = false;
        InitializeDateFilters();
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<HistoryEventGroup> filtered = _allGroups;

        if (_eventTypeFilter.SelectedItem is string selectedType && selectedType != EventTypeOptions[0])
        {
            filtered = filtered.Where(item => item.EventType == selectedType);
        }

        if (_fromDateEnabledCheckBox.Checked)
        {
            filtered = filtered.Where(item => item.Timestamp >= _fromDatePicker.Value.Date);
        }

        if (_toDateEnabledCheckBox.Checked)
        {
            var endExclusive = _toDatePicker.Value.Date.AddDays(1);
            filtered = filtered.Where(item => item.Timestamp < endExclusive);
        }

        var filteredGroups = filtered
            .OrderByDescending(item => item.Timestamp)
            .ToList();

        PopulateTree(filteredGroups);
        _statusLabel.Text = $"Showing {filteredGroups.Count} of {_allGroups.Count} grouped events.";
        UpdateDetailsPane();
    }

    private void PopulateTree(IEnumerable<HistoryEventGroup> groups)
    {
        var nodes = groups
            .Select(group =>
            {
                var groupNode = new TreeNode(FormatGroupNode(group))
                {
                    Tag = group
                };

                foreach (var historyEvent in group.Events)
                {
                    groupNode.Nodes.Add(new TreeNode(FormatEventNode(historyEvent))
                    {
                        Tag = historyEvent
                    });
                }

                return groupNode;
            })
            .ToArray();

        _historyTree.BeginUpdate();
        _historyTree.Nodes.Clear();
        _historyTree.Nodes.AddRange(nodes);
        _historyTree.EndUpdate();

        if (_historyTree.Nodes.Count > 0)
        {
            _historyTree.SelectedNode = _historyTree.Nodes[0];
        }
    }

    private void UpdateDetailsPane()
    {
        if (_historyTree.SelectedNode?.Tag is null)
        {
            _detailsTextBox.Clear();
            return;
        }

        if (_historyTree.SelectedNode.Tag is HistoryEventGroup selectedGroup)
        {
            _detailsTextBox.Text = BuildGroupDetails(selectedGroup);
            return;
        }

        if (_historyTree.SelectedNode.Tag is not HistoryEvent selectedEvent)
        {
            _detailsTextBox.Clear();
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine($"Timestamp : {selectedEvent.Timestamp:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"Type      : {selectedEvent.EventType}");
        builder.AppendLine($"Provider  : {selectedEvent.ProviderName}");
        builder.AppendLine($"Event ID  : {selectedEvent.EventId}");
        builder.AppendLine($"User      : {selectedEvent.User}");
        builder.AppendLine();
        builder.AppendLine("Details");
        builder.AppendLine(selectedEvent.Details);

        _detailsTextBox.Text = builder.ToString();
    }

    private void ExportCsv()
    {
        var visibleGroups = _historyTree.Nodes
            .Cast<TreeNode>()
            .Select(node => node.Tag)
            .OfType<HistoryEventGroup>()
            .ToList();

        if (visibleGroups.Count == 0)
        {
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = $"windows-reboot-history-{DateTime.Now:yyyyMMdd-HHmmss}.csv"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var lines = new List<string>
        {
            "GroupTimestamp,GroupType,EventTimestamp,EventType,Provider,EventId,User,Details"
        };

        lines.AddRange(visibleGroups.SelectMany(group => group.Events.Select(item => string.Join(",",
            Csv(group.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")),
            Csv(group.EventType),
            Csv(item.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")),
            Csv(item.EventType),
            Csv(item.ProviderName),
            Csv(item.EventId.ToString()),
            Csv(item.User),
            Csv(item.Details)))));

        File.WriteAllLines(dialog.FileName, lines, Encoding.UTF8);
        _statusLabel.Text = $"Exported CSV to {dialog.FileName}";
    }

    private static string BuildGroupDetails(HistoryEventGroup group)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Timestamp       : {group.Timestamp:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"Type            : {group.EventType}");
        builder.AppendLine($"Related events  : {group.Events.Count}");
        builder.AppendLine();
        builder.AppendLine("Related Windows events");

        foreach (var historyEvent in group.Events)
        {
            builder.AppendLine($"- {historyEvent.Timestamp:yyyy-MM-dd HH:mm:ss}  {historyEvent.ProviderName}  {historyEvent.EventId}");
            builder.AppendLine($"  User    : {historyEvent.User}");
            builder.AppendLine($"  Details : {historyEvent.Details}");
            builder.AppendLine();
        }

        return builder.ToString().TrimEnd();
    }

    private static string FormatGroupNode(HistoryEventGroup group)
    {
        return $"{group.Timestamp:yyyy-MM-dd HH:mm:ss}  {group.EventType,-20}  {group.Events.Count,2} events";
    }

    private static string FormatEventNode(HistoryEvent historyEvent)
    {
        return $"{historyEvent.Timestamp:HH:mm:ss}  {historyEvent.ProviderName,-32}  {historyEvent.EventId,5}";
    }

    private static string Csv(string value)
    {
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}