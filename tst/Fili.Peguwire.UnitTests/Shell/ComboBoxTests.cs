using System.Globalization;
using System.Xml.Linq;
using Avalonia.Data;
using Fili.Peguwire.Shell;

namespace Fili.Peguwire.UnitTests;

/// <summary>A ComboBox whose list is replaced never writes null into the choice it is bound to.</summary>
public class ComboBoxTests
{
    static readonly XNamespace Avalonia = "https://github.com/avaloniaui";

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    [Fact]
    public void Every_combo_box_keeps_its_choice_when_its_list_is_replaced()
    {
        var boxes = Directory.GetFiles(Path.Combine(RepoRoot(), "src"), "*.axaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(f => XDocument.Load(f).Descendants(Avalonia + "ComboBox").Select(b => (File: Path.GetFileName(f), Box: b)))
            .Where(x => x.Box.Attribute("SelectedItem") is not null)
            .ToList();

        Assert.NotEmpty(boxes);
        var missing = boxes
            .Where(x => !x.Box.Attribute("SelectedItem")!.Value.Contains("ShellConverters.KeepChoice", StringComparison.Ordinal))
            .Select(x => $"{x.File}: {x.Box.Attribute("SelectedItem")!.Value}")
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void A_cleared_selection_is_not_written_back_and_a_chosen_one_is()
    {
        var keep = ShellConverters.KeepChoice;
        var choice = new object();

        Assert.Same(BindingOperations.DoNothing, keep.ConvertBack(null, typeof(object), null, CultureInfo.InvariantCulture));
        Assert.Same(choice, keep.ConvertBack(choice, typeof(object), null, CultureInfo.InvariantCulture));
        Assert.Same(choice, keep.Convert(choice, typeof(object), null, CultureInfo.InvariantCulture));
    }
}
