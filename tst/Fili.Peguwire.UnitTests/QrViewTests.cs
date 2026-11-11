using Avalonia;
using Fili.Peguwire.Pairing;

namespace Fili.Peguwire.UnitTests;

/// <summary>The QR code takes only the room it draws.</summary>
public class QrViewTests
{
    [Theory]
    [InlineData(21, 319)]   // 29 cells: 11 px modules
    [InlineData(105, 226)]  // 113 cells: 2 px modules, where a 320 square left a band of 94 empty
    public void It_asks_for_the_square_of_whole_modules_it_draws(int count, double side)
    {
        var view = new QrView(new bool[count, count]);

        view.Measure(new Size(400, double.PositiveInfinity));

        Assert.Equal(new Size(side, side), view.DesiredSize);
    }

    [Fact]
    public void A_narrow_dialog_shrinks_it_to_whole_modules()
    {
        var view = new QrView(new bool[21, 21]);

        view.Measure(new Size(100, 500));

        Assert.Equal(new Size(87, 87), view.DesiredSize); // 3 px modules × 29 cells
    }
}
