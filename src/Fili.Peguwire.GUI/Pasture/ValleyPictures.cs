using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using static Fili.Peguwire.Localization.Texts;

namespace Fili.Peguwire.Pasture;

/// <summary>The valley's ground, water, paths and bridges, and how a farm is reached.</summary>
internal static class ValleyPictures
{
    internal static readonly IBrush Water = new SolidColorBrush(Color.FromRgb(74, 127, 135));
    internal static readonly IBrush PathColor = new SolidColorBrush(Color.FromRgb(205, 173, 115));

    /// <summary>How this device reaches <paramref name="farm"/>, as its bridge says.</summary>
    internal static string Route(ValleyFarm farm)
    {
        var active = farm.Machine.Active;
        var executable = active.Profile?.Arguments?.FirstOrDefault()?.Split('/', '\\').Last();
        return !active.IsRemote ? Tr.Pasture_ValleyHere : active.Profile?.Paired?.Kind switch
        {
            "ssh" => "SSH", "web" => "HTTPS", "relay" => Tr.Pasture_ValleyRelay, "rdp" => "RDP",
            _ when string.Equals(executable, "ssh", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(executable, "ssh.exe", StringComparison.OrdinalIgnoreCase) => "SSH",
            _ => Tr.Pasture_ValleyRoute,
        };
    }

    internal sealed class GrassPicture : Control
    {
        public GrassPicture()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            PastureLooks.Changed += InvalidateVisual;
            InvalidateVisual();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            PastureLooks.Changed -= InvalidateVisual;
            base.OnDetachedFromVisualTree(e);
        }

        public override void Render(DrawingContext context)
        {
            var unit = PastureDrawing.Unit(this, 2 * SpriteSheet.Cell, SpriteSheet.Cell);
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform(Matrix.CreateScale(unit, unit)))
                PastureScene.DrawGround(context, Bounds.Width / unit, Bounds.Height / unit);
        }
    }

    internal sealed class BridgePicture : Control
    {
        bool _live;
        bool _across;

        public BridgePicture()
        {
            IsHitTestVisible = false;
            ZIndex = 1;
            AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        }

        public void SetOrientation(bool across)
        {
            _across = across;
            Height = across ? 48 : 56;
            VerticalAlignment = across ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            Margin = across ? new Thickness(0, 17, 0, 0) : default;
            InvalidateVisual();
        }

        public void SetLive(bool live)
        {
            if (_live == live)
                return;
            _live = live;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            var (width, height) = (Bounds.Width, Bounds.Height);
            if (width <= 0)
                return;
            if (!_across)
                context.FillRectangle(Water, new Rect(Bounds.Size));
            using (context.PushRenderOptions(PastureScene.Nearest))
            using (context.PushTransform((_across ? Matrix.Identity : Matrix.CreateRotation(Math.PI / 2)) *
                Matrix.CreateTranslation(width / 2, height / 2)))
                context.DrawImage(PastureScene.Sheet(_live ? PastureSprites.BridgeAcross : PastureSprites.BridgeBroken),
                    new Rect(-36, -24, 72, 48));
        }
    }
}
