using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Fili.Peguwire.Icons;
using Material.Icons;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Sessions;

/// <summary>
/// The *Agents* window's view (design 25 §3): the filters, the tabs and one table, built from
/// <see cref="CompareViewModel.Table"/>. A heading sorts its column; a cell says in full what it is
/// (median, middle half, sessions) when pointed at or read aloud; a value not reported is an X, never 0.
/// </summary>
public partial class CompareView : UserControl
{
    /// <summary>Raised when the person closes it.</summary>
    public event Action? Closed;

    /// <summary>Raised to ask a project row's new name; the window that hosts it asks.</summary>
    public event Action<StatRow>? RenameRequested;

    CompareViewModel? _vm;

    public CompareView()
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => Closed?.Invoke();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null)
            _vm.PropertyChanged -= OnChanged;
        _vm = DataContext as CompareViewModel;
        if (_vm is not null)
            _vm.PropertyChanged += OnChanged;
        Build();
    }

    void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CompareViewModel.Table))
            Build();
    }

    void Build()
    {
        var grid = Table;
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        if (_vm?.Table is not { } table || table.Rows.Count == 0)
            return;
        var quiet = this.FindResource("FiliTextSecondaryBrush") as IBrush;
        var divider = this.FindResource("FiliDividerBrush") as IBrush;
        foreach (var _ in table.Headers)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var c = 0; c < table.Headers.Count; c++)
            grid.Children.Add(Heading(table.Headers[c], c));
        for (var r = 0; r < table.Rows.Count; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var row = table.Rows[r];
            // A thin line between rows, under the whole row.
            var line = new Border { BorderBrush = divider, BorderThickness = new Thickness(0, 1, 0, 0), IsHitTestVisible = false };
            Grid.SetRow(line, r + 1);
            Grid.SetColumnSpan(line, table.Headers.Count);
            grid.Children.Add(line);
            for (var c = 0; c < row.Cells.Count; c++)
            {
                var cell = Cell(row.Cells[c], table.Headers[c].Numeric, quiet);
                if (c == 0 && row.Source.Project is not null)
                    cell = WithRename(cell, row);
                Grid.SetRow(cell, r + 1);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }
    }

    /// <summary>A heading: its words and, when sorted, which way; its note is its tooltip.</summary>
    Control Heading(CompareHeader h, int column)
    {
        var arrow = _vm?.Sorted is { } s && s.Column == column ? s.Descending ? " ↓" : " ↑" : "";
        var button = new Button
        {
            Classes = { "text", "heading" },
            Content = new TextBlock { Text = h.Text + arrow, Classes = { "body2" }, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 140,
                TextAlignment = h.Numeric ? TextAlignment.Right : TextAlignment.Left },
            HorizontalContentAlignment = h.Numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        if (h.Note is { } note)
            ToolTip.SetTip(button, note);
        AutomationProperties.SetName(button, h.Note is { } n ? $"{h.Text}. {n}" : h.Text);
        button.Click += (_, _) => _vm?.SortBy(column);
        Grid.SetColumn(button, column);
        return button;
    }

    /// <summary>A cell: its value, "too few (n)" quieter, or an X where nothing was reported; it says in full what it is.</summary>
    static Control Cell(CompareCell cell, bool numeric, IBrush? quiet)
    {
        Control shown;
        if (cell.Kind == StatKind.NotReported)
            shown = new PathIcon { Data = PeguIcons.Get(MaterialIconKind.Close), Width = 12, Height = 12, Foreground = quiet, Margin = new Thickness(4, 6) };
        else
        {
            var text = new TextBlock { Text = cell.Text, Classes = { "body2", "cell" } };
            // Quieter where there are too few; otherwise the theme's own text colour (never set to none, which hides it).
            if (cell.Kind == StatKind.TooFew && quiet is not null)
                text.Foreground = quiet;
            shown = text;
            if (cell.Accent is { } accent)
            {
                // An agent's own colour beside its name; drawn only, the name says who it is.
                var dot = new Avalonia.Controls.Shapes.Ellipse
                {
                    Width = 10, Height = 10, Fill = Shell.IdentityPalette.Fill(accent), VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 0, 0), Classes = { "agentDot" },
                };
                AutomationProperties.SetAccessibilityView(dot, AccessibilityView.Raw);
                text.Margin = new Thickness(6, 6, 4, 6);
                shown = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, text } };
            }
        }
        shown.HorizontalAlignment = numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        shown.VerticalAlignment = VerticalAlignment.Center;
        // Heard as what it means ("Median 84k; middle half 61k to 97k; from 12 sessions"), not as the short form.
        if (cell.Tip != cell.Text)
            ToolTip.SetTip(shown, cell.Tip);
        AutomationProperties.SetName(shown, cell.Tip);
        return shown;
    }

    /// <summary>A project's name with a button to rename it on this device (design 25 Q1).</summary>
    Control WithRename(Control name, CompareRow row)
    {
        var tip = Fmt(Tr.Compare_Rename, row.Source.Name);
        var rename = new Button
        {
            Classes = { "icon", "small" },
            Content = new PathIcon { Data = PeguIcons.Get(MaterialIconKind.PencilOutline), Width = 14, Height = 14 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(rename, tip);
        AutomationProperties.SetName(rename, tip);
        rename.Click += (_, _) => RenameRequested?.Invoke(row.Source);
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { name, rename } };
    }
}
