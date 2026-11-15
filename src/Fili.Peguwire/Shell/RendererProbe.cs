using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;

namespace Fili.Peguwire.Shell;

/// <summary>
/// A one-pixel, see-through control that reads the graphics renderer's name (<c>GL_RENDERER</c>) once
/// OpenGL is up, hands it on and asks to be removed. Drawing without OpenGL never starts it.
/// </summary>
internal sealed class RendererProbe(Action<string?> found) : OpenGlControlBase
{
    bool _done;

    protected override void OnOpenGlInit(GlInterface gl)
    {
        if (_done)
            return;
        _done = true;
        var renderer = gl.GetString(GlConsts.GL_RENDERER);
        Avalonia.Threading.Dispatcher.UIThread.Post(() => found(renderer));
    }

    /// <summary>OpenGL could not start for this control: nothing to read.</summary>
    protected override void OnOpenGlLost()
    {
        if (_done)
            return;
        _done = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => found(null));
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        gl.ClearColor(0, 0, 0, 0);
        gl.Clear(GlConsts.GL_COLOR_BUFFER_BIT);
    }
}
