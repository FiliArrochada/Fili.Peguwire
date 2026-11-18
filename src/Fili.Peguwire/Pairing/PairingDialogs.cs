using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Fili.Peguwire.Localization.Texts;
using Fili.Peguwire.Transport;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// The Pair dialog's content, for any <c>IDialogHost</c> (docs/design/17): pairing is one idea
/// with two sides, letting a device in to this machine's core and joining a computer, and the dialog
/// shows the ones this device has.
/// </summary>
public static class PairingDialogs
{
    /// <summary>
    /// Both sides where both exist (a tab each; a scanned <paramref name="link"/> opens on joining),
    /// else the one there is. <paramref name="letIn"/> holds the ways this machine can let a device in
    /// (empty: it cannot); with several, the person chooses one. <paramref name="addConnection"/>, where
    /// typed connections exist, is offered for a computer reached another way.
    /// </summary>
    public static Control PairDevice(IReadOnlyList<IPairingMethod> letIn, IComputerPairing? join, Action close, string? link = null, Action? addConnection = null)
    {
        Control content;
        if (letIn.Count > 0 && join is not null)
        {
            var tabs = new TabControl
            {
                Items =
                {
                    new TabItem { Header = Tr.Pair_LetIn, Content = GiveAccess(letIn, close) },
                    new TabItem { Header = Tr.Pair_Join, Content = Join(join, close, link) },
                },
            };
            tabs.SelectedIndex = link is null ? 0 : 1;
            content = tabs;
        }
        else
            content = letIn.Count > 0 ? GiveAccess(letIn, close) : Join(join ?? throw new ArgumentNullException(nameof(join)), close, link);

        if (addConnection is null)
            return content;
        // A computer reached another way (a jump host, WSL, a script) is a typed connection in Settings.
        // Text above its button, as a dialog sized to its content measures a row before its text wraps.
        var open = Button(Tr.Pair_AddConnection, addConnection);
        open.HorizontalAlignment = HorizontalAlignment.Right;
        var other = new StackPanel { Margin = new Thickness(24, 0, 24, 16), MaxWidth = 480, Spacing = 4, Children = { Caption(Tr.Pair_OtherWay), open } };
        var divider = new Border { Height = 1, Margin = new Thickness(24, 0, 24, 12) };
        divider.Bind(Border.BackgroundProperty, divider.GetResourceObservable("FiliDividerBrush"));
        return new StackPanel { Children = { content, divider, other } };
    }

    /// <summary>
    /// Letting a device in: the one way there is, or a choice of ways above the chosen one's steps.
    /// Every way is listed, an unavailable one saying why when chosen (with its devices still listed).
    /// </summary>
    static Control GiveAccess(IReadOnlyList<IPairingMethod> methods, Action close)
    {
        if (methods.Count == 1)
            return LetIn(methods[0], close);
        var steps = new ContentControl();
        var choice = new ComboBox
        {
            ItemsSource = methods.Select(m => m.Name).ToList(), HorizontalAlignment = HorizontalAlignment.Stretch,
            // The first that can be used, so the dialog opens on something that works.
            SelectedIndex = Math.Max(0, methods.ToList().FindIndex(m => m.Unavailable is null)),
        };
        Avalonia.Automation.AutomationProperties.SetName(choice, Tr.Pair_Method);
        steps.Content = LetIn(methods[choice.SelectedIndex], close);
        choice.SelectionChanged += (_, _) =>
        {
            if (choice.SelectedIndex >= 0)
                steps.Content = LetIn(methods[choice.SelectedIndex], close);
        };
        var top = Labelled(Tr.Pair_Method, choice);
        top.Margin = new Thickness(24, 16, 24, 0);
        top.MaxWidth = 480;
        return new StackPanel { Children = { top, steps } };
    }

    /// <summary>
    /// Letting a device in one way: what it does (for SSH, the key line and what it may run), then the
    /// QR code and the same link as text. Devices let in are listed with Unpair. Nothing changes until
    /// the person presses the button that says what it adds.
    /// </summary>
    static Control LetIn(IPairingMethod pairing, Action close)
    {
        var body = Body(480);

        // Why the last Unpair failed (Windows' prompt refused…), shown under the list until the next one.
        string? unpairError = null;

        // Each step replaces the body, and the control that had focus (Add key, Unpair) with it: focus
        // would be nowhere, so a keyboard or a screen reader could not reach the buttons, nor Escape
        // the dialog. Put it on the new step's first control (not on the first step: the dialog does).
        var shown = false;
        void FocusSoon(Control control)
        {
            if (shown)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => control.Focus(NavigationMethod.Tab), Avalonia.Threading.DispatcherPriority.Loaded);
        }

        // Devices let in before stay listed, with Unpair, even when no new one can be.
        void AddDevices(Action again)
        {
            var devices = pairing.Devices();
            if (devices.Count == 0)
            {
                // A code cancelled whose key could not be taken out, with no device listed.
                if (unpairError is { } alone)
                    body.Children.Add(Caption(alone));
                return;
            }
            var list = new StackPanel { Spacing = 4 };
            foreach (var device in devices)
                list.Children.Add(DeviceRow(device, () =>
                {
                    try
                    {
                        pairing.Unpair(device.Id);
                        unpairError = null;
                    }
                    catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
                    {
                        unpairError = e.Message;
                    }

                    again();
                }));
            if (unpairError is { } error)
                list.Children.Add(Caption(error));
            body.Children.Add(Labelled(Tr.Pair_PairedDevices, list));
        }

        void ShowUnavailable(string why)
        {
            body.Children.Clear();
            body.Children.Add(Text(why));
            AddDevices(() => ShowUnavailable(why));
            var ok = Button(Tr.Common_Ok, close, primary: true);
            body.Children.Add(Buttons(ok));
            FocusSoon(ok);
        }

        if (pairing.Unavailable is { } why)
        {
            ShowUnavailable(why);
            shown = true;
            return body;
        }

        // A way set up before it offers (a relay): its address and key, asked here, kept by the way itself.
        void ShowSetup(IPairingSetup setup)
        {
            body.Children.Clear();
            body.Children.Add(Text(setup.SetupExplain));
            var address = new TextBox { Text = setup.Address };
            FocusSoon(address);
            Avalonia.Automation.AutomationProperties.SetName(address, setup.AddressLabel);
            body.Children.Add(Labelled(setup.AddressLabel, address));
            var key = new TextBox { PasswordChar = '•' };
            Avalonia.Automation.AutomationProperties.SetName(key, setup.KeyLabel);
            body.Children.Add(Labelled(setup.KeyLabel, key));
            if (setup.IsSetUp)
                body.Children.Add(Caption(Tr.Pair_SetupKeepKey));
            var setupError = Caption("");
            setupError.Bind(TextBlock.ForegroundProperty, setupError.GetResourceObservable("FiliErrorTextBrush"));
            setupError.IsVisible = false;
            body.Children.Add(setupError);
            var leave = setup.IsSetUp ? Button(Tr.Common_Back, () => ShowStart()) : Button(Tr.Common_Cancel, close);
            body.Children.Add(Buttons(leave, Button(Tr.Common_Save, () =>
            {
                if (setup.SetUp(address.Text ?? "", key.Text ?? "") is { } wrong)
                {
                    (setupError.Text, setupError.IsVisible) = (wrong, true);
                    return;
                }

                ShowStart();
            }, primary: true)));
        }

        if (pairing is IPairingSetup { IsSetUp: false } notSetUp)
        {
            ShowSetup(notSetUp);
            shown = true;
            return body;
        }

        // Back from the code keeps what was typed.
        void ShowStart(string? deviceName = null, string? address = null, int? portNumber = null)
        {
            body.Children.Clear();
            body.Children.Add(Text(pairing.Explain));
            // No placeholder: the theme floats it above a filled box as a second label.
            var name = new TextBox { Text = deviceName ?? Tr.Pair_DefaultDeviceName };
            FocusSoon(name);
            Avalonia.Automation.AutomationProperties.SetName(name, Tr.Pair_DeviceName);
            body.Children.Add(Labelled(Tr.Pair_DeviceName, name));
            if (pairing is IPairingSetup setup)
            {
                // Reached through what was set up, not at an address of this machine's.
                var through = new DockPanel();
                var change = Button(Tr.Pair_SetupChange, () => ShowSetup(setup));
                DockPanel.SetDock(change, Dock.Right);
                through.Children.Add(change);
                through.Children.Add(Text(Fmt(Tr.Pair_Through, setup.Through)));
                body.Children.Add(through);
                if (setup.Problem is { } problem)
                {
                    var trouble = Caption(problem);
                    trouble.Bind(TextBlock.ForegroundProperty, trouble.GetResourceObservable("FiliErrorTextBrush"));
                    body.Children.Add(trouble);
                }
            }

            if (pairing is IPairingSetup || !pairing.AsksAddress)
            {
                // No address of this machine's to ask for: the code says how the device finds it.
                foreach (var note in pairing.Notes)
                    body.Children.Add(Caption(note));
                AddDevices(() => ShowStart());
                body.Children.Add(Buttons(Button(Tr.Common_Cancel, close),
                    Button(Tr.Pair_AddKey, () => ShowCode(name.Text ?? Tr.Pair_DefaultDeviceName, pairing.DefaultHost, pairing.DefaultPort), primary: true)));
                return;
            }

            // Where the other device reaches this machine: filled in, changed for a VPN name or a forwarded port.
            var host = new TextBox { Text = address ?? pairing.DefaultHost };
            Avalonia.Automation.AutomationProperties.SetName(host, Tr.Pair_Address);
            var port = new TextBox { Text = (portNumber ?? pairing.DefaultPort).ToString(System.Globalization.CultureInfo.InvariantCulture), Width = 90 };
            Avalonia.Automation.AutomationProperties.SetName(port, Tr.Pair_Port);
            var where = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,Auto") };
            where.Children.Add(Labelled(Tr.Pair_Address, host));
            var portField = Labelled(Tr.Pair_Port, port);
            Grid.SetColumn(portField, 2);
            where.Children.Add(portField);
            body.Children.Add(where);
            body.Children.Add(Caption(Tr.Pair_AddressNote));
            var whereError = Caption("");
            whereError.Bind(TextBlock.ForegroundProperty, whereError.GetResourceObservable("FiliErrorTextBrush"));
            whereError.IsVisible = false;
            body.Children.Add(whereError);
            foreach (var note in pairing.Notes)
                body.Children.Add(Caption(note));
            AddDevices(() => ShowStart());
            body.Children.Add(Buttons(Button(Tr.Common_Cancel, close), Button(Tr.Pair_AddKey, () =>
            {
                var address = (host.Text ?? "").Trim();
                if (address.Length == 0 || address.Any(char.IsWhiteSpace) || !int.TryParse(port.Text, out var number) || number is < 1 or > 65535)
                {
                    (whereError.Text, whereError.IsVisible) = (Tr.Pair_BadAddress, true);
                    return;
                }

                ShowCode(name.Text ?? Tr.Pair_DefaultDeviceName, address, number);
            }, primary: true)));
        }

        void ShowCode(string deviceName, string address, int portNumber)
        {
            PairingOffer offer;
            try
            {
                offer = pairing.Offer(deviceName, address, portNumber);
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                body.Children.Clear();
                body.Children.Add(Text(Fmt(Tr.Pair_CouldNot, e.Message)));
                var shut = Button(Tr.Common_Close, close, primary: true);
                body.Children.Add(Buttons(Button(Tr.Common_Back, () => ShowStart(deviceName, address, portNumber)), shut));
                FocusSoon(shut);
                return;
            }

            body.Children.Clear();
            body.Children.Add(Text(Tr.Pair_Scan));
            body.Children.Add(new QrView(offer.Modules) { HorizontalAlignment = HorizontalAlignment.Center });
            body.Children.Add(Caption(offer.Warning));
            // The link as text, with a copy button beside it (for a device that cannot scan).
            var link = offer.Link;
            var copy = new Button { Classes = { "icon", "small" }, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0) };
            var copyIcon = new PathIcon { Data = Icons.PeguIcons.Get(Material.Icons.MaterialIconKind.ContentCopy) };
            copy.Content = copyIcon;
            ToolTip.SetTip(copy, Tr.Pair_CopyCode);
            Avalonia.Automation.AutomationProperties.SetName(copy, Tr.Pair_CopyCode);
            copy.Click += async (_, _) =>
            {
                if (await CopySecretAsync(copy, link))
                {
                    // Said in place, then back to the copy icon.
                    copyIcon.Data = Icons.PeguIcons.Get(Material.Icons.MaterialIconKind.Check);
                    ToolTip.SetTip(copy, Tr.Pair_Copied);
                    Avalonia.Automation.AutomationProperties.SetName(copy, Tr.Pair_Copied);
                    await Task.Delay(TimeSpan.FromSeconds(2));
                    copyIcon.Data = Icons.PeguIcons.Get(Material.Icons.MaterialIconKind.ContentCopy);
                    ToolTip.SetTip(copy, Tr.Pair_CopyCode);
                    Avalonia.Automation.AutomationProperties.SetName(copy, Tr.Pair_CopyCode);
                }
            };
            DockPanel.SetDock(copy, Dock.Right);
            body.Children.Add(new DockPanel
            {
                Children =
                {
                    copy,
                    new SelectableTextBlock
                    {
                        Text = link, TextWrapping = TextWrapping.Wrap, FontSize = 10, MaxHeight = 64,
                        FontFamily = new FontFamily("Cascadia Mono,Consolas,monospace"),
                    },
                },
            });
            // Cancel (owner: named so, and it goes back) takes the key just added out again (no device has
            // it yet, or the one that scanned it can no longer connect) and returns to the form as typed,
            // saying why when the key could not be taken out. Done keeps it, listed with Unpair.
            var done = Button(Tr.Common_Done, close, primary: true);
            body.Children.Add(Buttons(Button(Tr.Common_Cancel, () =>
            {
                try
                {
                    pairing.Unpair(offer.Id);
                    unpairError = null;
                }
                catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    unpairError = e.Message;
                }

                ShowStart(deviceName, address, portNumber);
            }), done));
            FocusSoon(done);
        }

        ShowStart();
        shown = true;
        return body;
    }

    /// <summary>
    /// Joining a computer: where the code comes from, and a box to paste it; scanning with the camera
    /// app opens the link in Peguwire instead. Pairing adds the computer to those already paired (the
    /// same computer and account paired again replaces its old key) and switches to it; each paired
    /// computer is listed with Forget.
    /// </summary>
    static Control Join(IComputerPairing pairing, Action close, string? link = null)
    {
        var body = Body(480);
        body.Children.Add(Text(Tr.Pair_ComputerExplain));
        // Which computer is in use, and the paired list, are filled again after Forget.
        var now = Caption("");
        body.Children.Add(now);
        if (pairing.Machines.Count > 0)
        {
            var list = new StackPanel { Spacing = 4 };
            var section = Labelled(Tr.Main_Computers, list);
            void Fill()
            {
                now.Text = pairing.Machine is { } current ? Fmt(Tr.Pair_PairedNow, current.Name, current.Reach) : "";
                now.IsVisible = pairing.Machine is not null;
                section.IsVisible = pairing.Machines.Count > 0;
                list.Children.Clear();
                foreach (var machine in pairing.Machines)
                {
                    var row = new DockPanel();
                    var forget = Button(Tr.Pair_Forget, () =>
                    {
                        pairing.Forget(machine.Id);
                        Fill();
                    });
                    DockPanel.SetDock(forget, Dock.Right);
                    row.Children.Add(forget);
                    row.Children.Add(new TextBlock
                    {
                        Text = $"{machine.Name} ({machine.Reach})", Classes = { "body2" },
                        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
                    });
                    list.Children.Add(row);
                }
            }

            Fill();
            body.Children.Add(section);
        }
        else
            now.IsVisible = false;
        // A scanned link arrives here filled in: pairing still waits for Pair, so a link alone changes nothing.
        // No placeholder: the theme floats it above a filled box as a label; the label above says it instead.
        var box = new TextBox { Text = link, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 80, MaxHeight = 160 };
        Avalonia.Automation.AutomationProperties.SetName(box, Tr.Pair_CodeName);
        var error = new TextBlock { Classes = { "body2" }, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        error.Bind(TextBlock.ForegroundProperty, error.GetResourceObservable("FiliErrorTextBrush"));
        body.Children.Add(Labelled(Tr.Pair_CodeLabel, box));
        body.Children.Add(error);
        var buttons = new List<Button> { Button(Tr.Common_Cancel, close) };
        buttons.Add(Button(Tr.Pair_Pair, () =>
        {
            if (pairing.Pair(box.Text ?? "") is { } why)
                (error.Text, error.IsVisible) = (why, true);
            else
                close();
        }, primary: true));
        body.Children.Add(Buttons([.. buttons]));
        return body;
    }

    // Windows' clipboard formats that keep an entry out of clipboard history (Win+V) and cloud sync:
    // a pairing link carries the device's private key. Other platforms ignore them.
    static readonly DataFormat<byte[]> NotInHistory = DataFormat.CreateBytesPlatformFormat("CanIncludeInClipboardHistory");
    static readonly DataFormat<byte[]> NotToCloud = DataFormat.CreateBytesPlatformFormat("CanUploadToCloudClipboard");

    /// <summary>Puts a secret on the clipboard as text, marked for Windows to keep out of history and the cloud.</summary>
    static async Task<bool> CopySecretAsync(Visual anchor, string text)
    {
        if (TopLevel.GetTopLevel(anchor)?.Clipboard is not { } clipboard)
            return false;
        var item = DataTransferItem.CreateText(text);
        item.Set(NotInHistory, new byte[4]);   // DWORD 0: no
        item.Set(NotToCloud, new byte[4]);
        var data = new DataTransfer();
        data.Add(item);
        await clipboard.SetDataAsync(data);
        return true;
    }

    static StackPanel Body(double width) => new() { Margin = new Thickness(24, 16), Spacing = 14, MaxWidth = width };

    static TextBlock Text(string text) => new() { Text = text, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };

    static TextBlock Caption(string text)
    {
        var caption = new TextBlock { Text = text, Classes = { "caption" }, TextWrapping = TextWrapping.Wrap };
        caption.Bind(TextBlock.ForegroundProperty, caption.GetResourceObservable("FiliTextSecondaryBrush"));
        return caption;
    }

    /// <summary>A field under its heading, in the same quiet <c>section</c> style as the sidebar and Settings.</summary>
    static Control Labelled(string label, Control field) =>
        new StackPanel { Spacing = 4, Children = { new TextBlock { Text = label, Classes = { "section" } }, field } };

    static Control DeviceRow(PairedDevice device, Action unpair)
    {
        var row = new DockPanel();
        var button = Button(Tr.Pair_Unpair, unpair);
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);
        row.Children.Add(new TextBlock { Text = Fmt(Tr.Pair_Paired, device.Name), Classes = { "body2" }, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    static Button Button(string text, Action action, bool primary = false)
    {
        var button = new Button { Content = text, Classes = { primary ? "filled" : "text" } };
        if (primary)
            button.Classes.Add("primary");
        button.Click += (_, _) => action();
        return button;
    }

    static Control Buttons(params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        row.Children.AddRange(buttons);
        return row;
    }
}
