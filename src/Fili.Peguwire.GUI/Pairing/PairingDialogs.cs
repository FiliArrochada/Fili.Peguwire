using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Fili.Peguwire.Localization.Texts;
using Fili.Peguwire.Transport;

using Fili.Peguwire.Shell;

namespace Fili.Peguwire.Pairing;

/// <summary>
/// The Pair dialog's content, for any <c>IDialogHost</c> (docs/design/17): pairing is one idea
/// with two sides, letting a device in to this machine's core and joining a computer, and the dialog
/// shows the ones this device has.
/// </summary>
public static class PairingDialogs
{
    /// <summary>The VPNs this machine is on, offered for a device away from home; tests replace it.</summary>
    public static Func<IReadOnlyList<LocalNetwork.VirtualNetwork>> Networks { get; set; } = LocalNetwork.VirtualNetworks;

    /// <summary>
    /// Both sides where both exist (a tab each; a scanned <paramref name="link"/> opens on joining),
    /// else the one there is. <paramref name="letIn"/> holds the ways this machine can let a device in
    /// (empty: it cannot); with several, the person chooses one. <paramref name="addConnection"/>, where
    /// typed connections exist, is offered for a computer reached another way.
    /// </summary>
    public static Control PairDevice(IReadOnlyList<IPairingMethod> letIn, IComputerPairing? join, Action close, string? link = null, Action? addConnection = null,
        IDeviceArrivals? arrivals = null, ComputerLinks? links = null)
    {
        Control content;
        if (letIn.Count > 0 && join is not null)
        {
            var tabs = new TabControl
            {
                Items =
                {
                    new TabItem { Header = Tr.Pair_LetIn, Content = GiveAccess(letIn, close, arrivals) },
                    new TabItem { Header = Tr.Pair_Join, Content = Join(join, close, link, links) },
                },
            };
            tabs.SelectedIndex = link is null ? 0 : 1;
            content = tabs;
        }
        else
            content = letIn.Count > 0 ? GiveAccess(letIn, close, arrivals) : Join(join ?? throw new ArgumentNullException(nameof(join)), close, link, links);

        if (addConnection is null)
            return content;
        // A computer reached another way (a jump host, WSL, a script) is a typed connection in Settings.
        // Text above its button, as a dialog sized to its content measures a row before its text wraps.
        var open = Button(Tr.Pair_AddConnection, Material.Icons.MaterialIconKind.Plus, addConnection);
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
    static Control GiveAccess(IReadOnlyList<IPairingMethod> methods, Action close, IDeviceArrivals? arrivals)
    {
        if (methods.Count == 1)
            return LetIn(methods[0], close, arrivals);
        var steps = new ContentControl();
        var choice = new ComboBox
        {
            ItemsSource = methods.Select(m => m.Name).ToList(), HorizontalAlignment = HorizontalAlignment.Stretch,
            // The first that can be used, so the dialog opens on something that works.
            SelectedIndex = Math.Max(0, methods.ToList().FindIndex(m => m.Unavailable is null)),
        };
        Avalonia.Automation.AutomationProperties.SetName(choice, Tr.Pair_Method);
        steps.Content = LetIn(methods[choice.SelectedIndex], close, arrivals);
        choice.SelectionChanged += (_, _) =>
        {
            if (choice.SelectedIndex >= 0)
                steps.Content = LetIn(methods[choice.SelectedIndex], close, arrivals);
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
    static Control LetIn(IPairingMethod pairing, Action close, IDeviceArrivals? arrivals)
    {
        var body = Body(480);

        // The wait for the device shown with a code: stopped when the step changes or the dialog goes.
        CancellationTokenSource? waiting = null;
        void StopWaiting()
        {
            waiting?.Cancel();
            waiting?.Dispose();
            waiting = null;
        }
        // A tab switched away detaches the body: the wait stops, and starts again when it comes back.
        Action? resume = null;
        body.DetachedFromVisualTree += (_, _) => StopWaiting();
        body.AttachedToVisualTree += (_, _) => resume?.Invoke();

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
            var ok = Button(Tr.Common_Ok, Material.Icons.MaterialIconKind.Check, close, primary: true);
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
            var leave = setup.IsSetUp ? Button(Tr.Common_Back, Material.Icons.MaterialIconKind.ArrowLeft, () => ShowStart()) : Button(Tr.Common_Cancel, Material.Icons.MaterialIconKind.Close, close);
            body.Children.Add(Buttons(leave, Button(Tr.Common_Save, Material.Icons.MaterialIconKind.ContentSave, () =>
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
            StopWaiting();
            resume = null;
            body.Children.Clear();
            // One line of what this is for; what the way does, and its notes, wait behind More about this.
            body.Children.Add(Text(Tr.Pair_GiveIntro));
            // What is known to keep a device out whatever the address (the server turns this account away).
            foreach (var warning in pairing.Warnings)
                body.Children.Add(Warn(Caption(warning)));
            // No placeholder: the theme floats it above a filled box as a second label.
            var name = new TextBox { Text = deviceName ?? Tr.Pair_DefaultDeviceName };
            FocusSoon(name);
            Avalonia.Automation.AutomationProperties.SetName(name, Tr.Pair_DeviceName);
            body.Children.Add(Labelled(Tr.Pair_DeviceName, name));
            if (pairing is IPairingSetup setup)
            {
                // Reached through what was set up, not at an address of this machine's.
                var through = new DockPanel();
                var change = Button(Tr.Pair_SetupChange, Material.Icons.MaterialIconKind.Pencil, () => ShowSetup(setup));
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
                body.Children.Add(More([pairing.Explain, .. pairing.Notes]));
                AddDevices(() => ShowStart());
                body.Children.Add(Buttons(Button(Tr.Common_Cancel, Material.Icons.MaterialIconKind.Close, close),
                    Button(Tr.Pair_AddKey, Material.Icons.MaterialIconKind.KeyPlus, () => ShowCode(name.Text ?? Tr.Pair_DefaultDeviceName, pairing.DefaultHost, pairing.DefaultPort), primary: true)));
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

            // Where the other device is picks the address: this network's, or a VPN's when away from home.
            var vpn = Networks().FirstOrDefault();
            var here = new RadioButton { Content = Tr.Pair_WhereHere, GroupName = "where" };
            var away = new RadioButton { Content = Tr.Pair_WhereAway, GroupName = "where" };
            var whereNote = Caption("");
            void Placed(bool home, bool fill)
            {
                if (fill)
                    host.Text = home ? pairing.DefaultHost : vpn?.Address ?? host.Text;
                whereNote.Text = home ? Tr.Pair_WhereHereNote : vpn is { } v ? Fmt(Tr.Pair_WhereVpnNote, v.Name) : Tr.Pair_WhereNoVpn;
            }
            // Back from the code: the address it had says which was chosen.
            var wasAway = address is not null && vpn is not null && address == vpn.Address;
            (wasAway ? away : here).IsChecked = true;
            Placed(!wasAway, fill: false);
            here.IsCheckedChanged += (_, _) => { if (here.IsChecked == true) Placed(true, fill: true); };
            away.IsCheckedChanged += (_, _) => { if (away.IsChecked == true) Placed(false, fill: true); };
            body.Children.Add(Labelled(Tr.Pair_Where, new StackPanel { Spacing = 2, Children = { here, away } }));
            body.Children.Add(whereNote);
            body.Children.Add(where);
            // The address's network, as it is typed or picked: a Public one warns (docs/design/26).
            var addressNote = Caption("");
            var addressWarning = Warn(Caption(""));
            Avalonia.Automation.AutomationProperties.SetLiveSetting(addressWarning, Avalonia.Automation.AutomationLiveSetting.Polite);
            void Describe()
            {
                var note = pairing.DescribeAddress(host.Text ?? "");
                (addressNote.Text, addressNote.IsVisible) = (note is { Warning: false } ? note.Text : "", note is { Warning: false });
                (addressWarning.Text, addressWarning.IsVisible) = (note is { Warning: true } ? note.Text : "", note is { Warning: true });
            }
            host.TextChanged += (_, _) => Describe();
            Describe();
            body.Children.Add(addressNote);
            body.Children.Add(addressWarning);
            // Several addresses (Wi-Fi and a cable, a VPN): each a button that fills the box, with its adapter.
            if (pairing.Addresses is { Count: > 1 } addresses)
            {
                var picks = new WrapPanel();
                foreach (var a in addresses)
                {
                    var pick = Button(Fmt(Tr.Pair_AddressPick, a.Address, Transport.SafeText.OneLine(a.Adapter, 60)), Material.Icons.MaterialIconKind.IpNetwork, () => host.Text = a.Address);
                    pick.Margin = new Thickness(0, 0, 8, 4);
                    picks.Children.Add(pick);
                }
                body.Children.Add(Labelled(Tr.Pair_Addresses, picks));
            }
            var whereError = Caption("");
            whereError.Bind(TextBlock.ForegroundProperty, whereError.GetResourceObservable("FiliErrorTextBrush"));
            whereError.IsVisible = false;
            body.Children.Add(whereError);
            body.Children.Add(More([pairing.Explain, Tr.Pair_AddressNote, .. pairing.Notes]));
            AddDevices(() => ShowStart());
            body.Children.Add(Buttons(Button(Tr.Common_Cancel, Material.Icons.MaterialIconKind.Close, close), Button(Tr.Pair_AddKey, Material.Icons.MaterialIconKind.KeyPlus, () =>
            {
                var address = (host.Text ?? "").Trim();
                if (Uri.CheckHostName(address) == UriHostNameType.Unknown || !int.TryParse(port.Text, out var number) || number is < 1 or > 65535)
                {
                    (whereError.Text, whereError.IsVisible) = (Tr.Pair_BadAddress, true);
                    return;
                }

                ShowCode(name.Text ?? Tr.Pair_DefaultDeviceName, address, number);
            }, primary: true)));
        }

        // Waits for the device of the code shown; once it has connected, says so in place of the code.
        void Wait(string id, string deviceName)
        {
            StopWaiting();
            var cts = waiting = new CancellationTokenSource();
            _ = WaitThenSayAsync();

            async Task WaitThenSayAsync()
            {
                try
                {
                    await arrivals!.WaitAsync(id, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (!cts.IsCancellationRequested)
                        ShowArrived(id, deviceName);
                });
            }
        }

        // The device connected: the code is put away (it has done its job), the device is listed.
        void ShowArrived(string id, string deviceName)
        {
            resume = null;
            StopWaiting();
            body.Children.Clear();
            var said = new TextBlock { Text = Fmt(Tr.Pair_Arrived, deviceName), Classes = { "subtitle1" }, TextWrapping = TextWrapping.Wrap };
            Avalonia.Automation.AutomationProperties.SetLiveSetting(said, Avalonia.Automation.AutomationLiveSetting.Polite);
            body.Children.Add(said);
            body.Children.Add(Text(Tr.Pair_ArrivedNote));
            // "Is paired" only while it is: unpairing that device here goes back to the start.
            AddDevices(() =>
            {
                if (pairing.Devices().Any(d => d.Id == id))
                    ShowArrived(id, deviceName);
                else
                    ShowStart();
            });
            var done = Button(Tr.Common_Done, Material.Icons.MaterialIconKind.Check, close, primary: true);
            body.Children.Add(Buttons(done));
            Avalonia.Threading.Dispatcher.UIThread.Post(() => done.Focus(NavigationMethod.Tab), Avalonia.Threading.DispatcherPriority.Loaded);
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
                var shut = Button(Tr.Common_Close, Material.Icons.MaterialIconKind.Close, close, primary: true);
                body.Children.Add(Buttons(Button(Tr.Common_Back, Material.Icons.MaterialIconKind.ArrowLeft, () => ShowStart(deviceName, address, portNumber)), shut));
                FocusSoon(shut);
                return;
            }

            body.Children.Clear();
            // What to do over there, as steps; then the code itself.
            body.Children.Add(Labelled(Tr.Pair_OnOtherDevice, Steps(offer.Steps)));
            body.Children.Add(new QrView(offer.Modules) { HorizontalAlignment = HorizontalAlignment.Center });
            // The link as text, with a copy button beside it (for a device that cannot scan).
            var link = offer.Link;
            var copy = new Button { Classes = { "icon", "small" }, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0) };
            var copyIcon = new PathIcon { Data = Icons.PeguIcons.Get(Material.Icons.MaterialIconKind.ContentCopy) };
            copy.Content = copyIcon;
            ToolTip.SetTip(copy, Tr.Pair_CopyCode);
            Avalonia.Automation.AutomationProperties.SetName(copy, Tr.Pair_CopyCode);
            // Said under the code when the clipboard stays busy (Remote Desktop's clipboard sync holds it).
            var copyFailed = Caption(Tr.Pair_CopyFailed);
            copyFailed.IsVisible = false;
            Avalonia.Automation.AutomationProperties.SetLiveSetting(copyFailed, Avalonia.Automation.AutomationLiveSetting.Polite);
            copy.Click += async (_, _) =>
            {
                var copied = await CopySecretAsync(copy, link);
                copyFailed.IsVisible = !copied;
                if (copied)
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
                        Text = link, TextWrapping = TextWrapping.Wrap, FontSize = TokenOf.BadgeFontSize(body), MaxHeight = 64,
                        FontFamily = TokenOf.TerminalFont,
                    },
                },
            });
            body.Children.Add(copyFailed);
            // The device's arrival, watched in this computer's core: the code turns into a confirmation.
            if (arrivals is not null)
            {
                var waitingText = Text(Fmt(Tr.Pair_WaitingForDevice, deviceName));
                Avalonia.Automation.AutomationProperties.SetLiveSetting(waitingText, Avalonia.Automation.AutomationLiveSetting.Polite);
                waitingText.VerticalAlignment = VerticalAlignment.Center;
                body.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12,
                    Children = { new ProgressBar { IsIndeterminate = true, Width = 48, VerticalAlignment = VerticalAlignment.Center }, waitingText },
                });
                // What this computer's server has seen of the device meanwhile (docs/design/26): read off the
                // UI thread every few seconds while this code is on screen.
                var serverNote = Caption("");
                serverNote.IsVisible = false;
                Avalonia.Automation.AutomationProperties.SetLiveSetting(serverNote, Avalonia.Automation.AutomationLiveSetting.Polite);
                body.Children.Add(serverNote);
                var shownAt = DateTimeOffset.Now;
                var watch = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                var asking = false;
                watch.Tick += async (_, _) =>
                {
                    // The code put away, or the dialog closed: stop reading the server's log.
                    if (!body.Children.Contains(serverNote) || TopLevel.GetTopLevel(serverNote) is not { IsVisible: true })
                    {
                        watch.Stop();
                        return;
                    }

                    if (asking)
                        return;
                    asking = true;
                    var note = await Task.Run(() => pairing.ServerNote(shownAt, DateTimeOffset.Now - shownAt));
                    asking = false;
                    if (note is null || serverNote.Text == note.Text)
                        return;
                    serverNote.Text = note.Text;
                    serverNote.IsVisible = true;
                    serverNote.Bind(TextBlock.ForegroundProperty, serverNote.GetResourceObservable(note.Warning ? "FiliErrorTextBrush" : "FiliTextSecondaryBrush"));
                };
                watch.Start();
                resume = () => Wait(offer.Id, deviceName);
                resume();
            }
            // The one thing to know about the code, in plain sight; where it connects and the rest behind More.
            body.Children.Add(Caption(Tr.Pair_OnlyYourOwn));
            body.Children.Add(More([offer.Warning]));
            // Cancel (owner: named so, and it goes back) takes the key just added out again (no device has
            // it yet, or the one that scanned it can no longer connect) and returns to the form as typed,
            // saying why when the key could not be taken out. Done keeps it, listed with Unpair.
            var done = Button(Tr.Common_Done, Material.Icons.MaterialIconKind.Check, close, primary: true);
            body.Children.Add(Buttons(Button(Tr.Common_Cancel, Material.Icons.MaterialIconKind.Close, () =>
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
    /// Under a joined computer, where this computer has a core: whether its terminals may reach it
    /// (design 21 §9.1). Off until the person asks, and asked with what it allows spelled out first; the
    /// line only shows once the core says how it stands, so it never offers what is already done.
    /// </summary>
    internal static Control LinkLine(ComputerLinks links, string computer)
    {
        var line = new StackPanel { Spacing = 4, Margin = new Thickness(12, 0, 0, 4), IsVisible = false };
        var said = Caption("");
        line.Children.Add(said);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        line.Children.Add(buttons);

        void Show(bool linked, string? error = null)
        {
            line.IsVisible = true;
            said.Text = error is not null ? Fmt(Tr.Pair_LinkFailed, error) : linked ? Tr.Pair_Linked : "";
            said.IsVisible = said.Text.Length > 0;
            buttons.Children.Clear();
            buttons.Children.Add(linked
                ? Button(Tr.Pair_Unlink, Material.Icons.MaterialIconKind.LinkOff, () => _ = ChangeAsync(() => links.UnlinkAsync(computer), false))
                : Button(Tr.Pair_Link, Material.Icons.MaterialIconKind.Link, Ask));
        }

        // What a link allows, said before it is made; Cancel leaves everything as it was.
        void Ask()
        {
            said.Text = Fmt(Tr.Pair_LinkConfirm, computer);
            said.IsVisible = true;
            buttons.Children.Clear();
            buttons.Children.Add(Button(Tr.Pair_LinkYes, Material.Icons.MaterialIconKind.Link, () => _ = ChangeAsync(() => links.LinkAsync(computer), true), primary: true));
            buttons.Children.Add(Button(Tr.Common_Cancel, Material.Icons.MaterialIconKind.Close, () => Show(false)));
        }

        async Task ChangeAsync(Func<Task> change, bool linkedAfter)
        {
            buttons.IsEnabled = false;
            try
            {
                await change();
                Show(linkedAfter);
            }
            catch (Exception e) when (e is LinkRefusedException or HerdrNet.HerdrException)
            {
                // Not linked either way: a link refused was never made, and an unlink clears the person's
                // confirmation before it asks the core, so the bridge no longer carries hc's dial there.
                Show(false, e.Message);
            }
            finally
            {
                buttons.IsEnabled = true;
            }
        }

        _ = LoadAsync();
        async Task LoadAsync()
        {
            try
            {
                if (await links.LinkedAsync([computer]) is { } linked)
                    Show(linked.Contains(computer));
            }
            catch (HerdrNet.HerdrException)
            {
                // Not connected to this computer's core: nothing to offer until it is.
            }
        }

        return line;
    }

    /// <summary>
    /// Joining a computer: where the code comes from, and a box to paste it; scanning with the camera
    /// app opens the link in Peguwire instead. Pairing adds the computer to those already paired (the
    /// same computer and account paired again replaces its old key) and switches to it; each paired
    /// computer is listed with Forget.
    /// </summary>
    /// <summary>
    /// An agent asked for a link (<c>peguwire link</c>, design 21 §10.3): the joined computer's own link line, the
    /// same option and confirmation as under it in *Get access*, and Done.
    /// </summary>
    public static Control LinkAsked(ComputerLinks links, string computer, Action close)
    {
        var body = Body(480);
        body.Children.Add(Text(Fmt(Tr.Ask_LinkReview, computer)));
        body.Children.Add(LinkLine(links, computer));
        body.Children.Add(Buttons(Button(Tr.Common_Done, Material.Icons.MaterialIconKind.Check, close, primary: true)));
        return body;
    }

    static Control Join(IComputerPairing pairing, Action close, string? link = null, ComputerLinks? links = null)
    {
        var body = Body(480);
        body.Children.Add(Labelled(Tr.Pair_OnComputer, Steps(
            [Fmt(Tr.Pair_JoinStepOpen, Tr.Pair_DeviceTitle, Tr.Main_Computers, Tr.Pair_LetIn), Tr.Pair_JoinStepScan])));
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
                    var forget = Button(Tr.Pair_Forget, Material.Icons.MaterialIconKind.Delete, () =>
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
                    if (links is not null)
                        list.Children.Add(LinkLine(links, machine.Name));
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
        body.Children.Add(Caption(Tr.Pair_JoinOnlyYourOwn));
        body.Children.Add(error);
        // Pair connects once before anything is kept (docs/design/26): a code that cannot connect says why
        // here, with what was tried, rather than later in a tooltip. One live line says how it goes.
        var status = Text(Tr.Conn_Connecting);
        status.IsVisible = false;
        Avalonia.Automation.AutomationProperties.SetLiveSetting(status, Avalonia.Automation.AutomationLiveSetting.Polite);
        var hint = Caption("");
        hint.IsVisible = false;
        var tried = new StackPanel { Spacing = 2 };
        var triedSection = new Expander { Header = Tr.Pair_Tried, Content = tried, HorizontalAlignment = HorizontalAlignment.Stretch, IsVisible = false };
        Avalonia.Automation.AutomationProperties.SetName(triedSection, Tr.Pair_Tried);
        var saveNote = Caption("");
        saveNote.IsVisible = false;
        body.Children.Add(status);
        body.Children.Add(hint);
        body.Children.Add(triedSection);
        body.Children.Add(saveNote);

        var details = "";
        var copy = Button(Tr.Pair_CopyDetails, Material.Icons.MaterialIconKind.ContentCopy, () => { });
        copy.Click += async (_, _) =>
        {
            if (!await CopyTextAsync(copy, details))
                (status.Text, status.IsVisible) = (Tr.Pair_CopyFailed, true);
        };
        var saveAnyway = Button(Tr.Pair_SaveAnyway, Material.Icons.MaterialIconKind.ContentSave, () => { });
        var pair = Button(Tr.Pair_Pair, Material.Icons.MaterialIconKind.LinkVariant, () => { }, primary: true);
        copy.IsVisible = saveAnyway.IsVisible = false;

        void Keep(string text)
        {
            if (pairing.Pair(text) is { } why)
                (error.Text, error.IsVisible) = (why, true);
            else
                close();
        }

        // A saved code that cannot connect is tried again at every start: said first, then saved on a second press.
        var saveAsked = false;
        saveAnyway.Click += (_, _) =>
        {
            if (!saveAsked)
            {
                saveAsked = true;
                saveNote.IsVisible = true;
                saveAnyway.WithIcon(Material.Icons.MaterialIconKind.ContentSave, Tr.Pair_SaveAnywayYes);
                return;
            }

            Keep(box.Text ?? "");
        };

        pair.Click += async (_, _) =>
        {
            var text = box.Text ?? "";
            error.IsVisible = hint.IsVisible = triedSection.IsVisible = saveNote.IsVisible = copy.IsVisible = saveAnyway.IsVisible = false;
            (saveAsked, saveAnyway.Content) = (false, Tr.Pair_SaveAnyway);
            (status.Text, status.IsVisible) = (Tr.Conn_Connecting, true);
            pair.IsEnabled = box.IsEnabled = false;
            var result = await pairing.CheckAsync(text);
            pair.IsEnabled = box.IsEnabled = true;
            status.IsVisible = false;
            if (result.Connected)
            {
                Keep(text);
                return;
            }

            if (result.NotACode)
            {
                (error.Text, error.IsVisible) = (result.Message, true);
                return;
            }

            // What happened and what to check, in the person's words; the steps folded; details to copy.
            (error.Text, error.IsVisible) = (result.Message, true);
            (hint.Text, hint.IsVisible) = (result.Hint, result.Hint is { Length: > 0 });
            tried.Children.Clear();
            foreach (var (step, words) in StepWords(result))
                tried.Children.Add(Caption(Fmt(Tr.Pair_CheckLine, words, step)));
            triedSection.IsVisible = true;
            saveNote.Text = Fmt(Tr.Pair_SaveAnywayNote, result.Name);
            details = result.Details;
            copy.IsVisible = saveAnyway.IsVisible = true;
            pair.WithIcon(Material.Icons.MaterialIconKind.Refresh, Tr.Pair_TryAgain);
            // It was disabled while checking, which took focus away: back on Try again for a keyboard and a screen reader.
            Avalonia.Threading.Dispatcher.UIThread.Post(() => pair.Focus(NavigationMethod.Tab), Avalonia.Threading.DispatcherPriority.Loaded);
        };
        body.Children.Add(Buttons(Button(Tr.Common_Cancel, Material.Icons.MaterialIconKind.Close, close), copy, saveAnyway, pair));
        return body;
    }

    /// <summary>Each step of a failed check, as "step: done / failed / not tried".</summary>
    static IEnumerable<(string State, string Step)> StepWords(PairingCheckResult result)
    {
        foreach (var step in Enum.GetValues<PairingStep>())
        {
            var words = step switch
            {
                PairingStep.Find => Fmt(Tr.Pair_CheckFind, result.Name),
                PairingStep.Reach => Tr.Pair_CheckReach,
                PairingStep.Check => Tr.Pair_CheckCheck,
                PairingStep.LetIn => Tr.Pair_CheckLetIn,
                _ => Tr.Pair_CheckOpen,
            };
            var state = step < result.FailedAt ? Tr.Pair_CheckDone : step == result.FailedAt ? Tr.Pair_CheckFailed : Tr.Pair_CheckNotTried;
            yield return (state, words);
        }
    }

    /// <summary>
    /// Puts plain text on the clipboard (not a secret: history and sync may keep it) and says so on the
    /// button for a moment; false when there is no clipboard or it stayed busy.
    /// </summary>
    internal static async Task<bool> CopyTextAsync(Button button, string text)
    {
        if (TopLevel.GetTopLevel(button)?.Clipboard is not { } clipboard)
            return false;
        var copied = await Shell.ClipboardAttempts.TryAsync(() =>
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateText(text));
            return clipboard.SetDataAsync(data);
        });
        if (copied)
        {
            var before = button.Content;
            var name = Avalonia.Automation.AutomationProperties.GetName(button);
            button.WithIcon(Material.Icons.MaterialIconKind.Check, Tr.Pair_Copied);
            await Task.Delay(TimeSpan.FromSeconds(2));
            button.Content = before;
            Avalonia.Automation.AutomationProperties.SetName(button, name);
        }

        return copied;
    }

    // Windows' clipboard formats that keep an entry out of clipboard history (Win+V) and cloud sync:
    // a pairing link carries the device's private key. Other platforms ignore them.
    static readonly DataFormat<byte[]> NotInHistory = DataFormat.CreateBytesPlatformFormat("CanIncludeInClipboardHistory");
    static readonly DataFormat<byte[]> NotToCloud = DataFormat.CreateBytesPlatformFormat("CanUploadToCloudClipboard");

    /// <summary>
    /// Puts a secret on the clipboard as text, marked for Windows to keep out of history and the cloud;
    /// false when there is no clipboard or it stayed busy (<see cref="Shell.ClipboardAttempts"/>).
    /// </summary>
    static async Task<bool> CopySecretAsync(Visual anchor, string text)
    {
        if (TopLevel.GetTopLevel(anchor)?.Clipboard is not { } clipboard)
            return false;
        return await Shell.ClipboardAttempts.TryAsync(() =>
        {
            var item = DataTransferItem.CreateText(text);
            item.Set(NotInHistory, new byte[4]);   // DWORD 0: no
            item.Set(NotToCloud, new byte[4]);
            var data = new DataTransfer();
            data.Add(item);
            return clipboard.SetDataAsync(data);
        });
    }

    static StackPanel Body(double width) => Shell.DialogParts.Body(14, width);

    static TextBlock Text(string text) => new() { Text = text, Classes = { "body2" }, TextWrapping = TextWrapping.Wrap };

    static TextBlock Caption(string text)
    {
        var caption = new TextBlock { Text = text, Classes = { "caption" }, TextWrapping = TextWrapping.Wrap };
        caption.Bind(TextBlock.ForegroundProperty, caption.GetResourceObservable("FiliTextSecondaryBrush"));
        return caption;
    }

    /// <summary>A caption in the theme's error colour: something that will keep a device out.</summary>
    static TextBlock Warn(TextBlock caption)
    {
        caption.Bind(TextBlock.ForegroundProperty, caption.GetResourceObservable("FiliErrorTextBrush"));
        return caption;
    }

    /// <summary>Numbered steps, each wrapping under its own text (the number hangs to the left).</summary>
    static Control Steps(IReadOnlyList<string> steps)
    {
        var list = new StackPanel { Spacing = 6 };
        for (var i = 0; i < steps.Count; i++)
        {
            var row = new DockPanel();
            var number = new TextBlock { Text = (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture) + ".", Classes = { "body2" }, Width = 20 };
            DockPanel.SetDock(number, Dock.Left);
            row.Children.Add(number);
            row.Children.Add(Text(steps[i]));
            list.Children.Add(row);
        }
        return list;
    }

    /// <summary>What most people need not read, folded away under More about this.</summary>
    static Control More(IReadOnlyList<string> lines)
    {
        var content = new StackPanel { Spacing = 8 };
        foreach (var line in lines.Where(l => !string.IsNullOrWhiteSpace(l)))
            content.Children.Add(Caption(line));
        var more = new Expander { Header = Tr.Pair_More, Content = content, HorizontalAlignment = HorizontalAlignment.Stretch };
        Avalonia.Automation.AutomationProperties.SetName(more, Tr.Pair_More);
        return more;
    }

    /// <summary>A field under its heading, in the same quiet <c>section</c> style as the sidebar and Settings.</summary>
    static Control Labelled(string label, Control field) =>
        new StackPanel { Spacing = 4, Children = { new TextBlock { Text = label, Classes = { "section" } }, field } };

    static Control DeviceRow(PairedDevice device, Action unpair)
    {
        var row = new DockPanel();
        var button = Button(Tr.Pair_Unpair, Material.Icons.MaterialIconKind.LinkOff, unpair);
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Add(button);
        row.Children.Add(new TextBlock { Text = Fmt(Tr.Pair_Paired, device.Name), Classes = { "body2" }, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    static Button Button(string text, Material.Icons.MaterialIconKind icon, Action action, bool primary = false)
    {
        var button = new Button { Classes = { primary ? "filled" : "text" } }.WithIcon(icon, text);
        if (primary)
            button.Classes.Add("primary");
        button.Click += (_, _) => action();
        return button;
    }

    static Control Buttons(params Button[] buttons) => Shell.DialogParts.Buttons(buttons);
}
