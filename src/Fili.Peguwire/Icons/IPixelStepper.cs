namespace Fili.Peguwire.Icons;

/// <summary>
/// Something drawn in steps of <see cref="PixelMotion"/>'s clock: a moving <see cref="PixelIcon"/>, or
/// a scene drawn by hand that holds several moving pictures and registers once for all of them.
/// </summary>
internal interface IPixelStepper
{
    /// <summary>
    /// The clock stepped, or motion was turned on or off: redraw if shown. Read the frame from
    /// <see cref="PixelMotion.Tick"/>, which is zero while motion is off.
    /// </summary>
    void Step();
}
