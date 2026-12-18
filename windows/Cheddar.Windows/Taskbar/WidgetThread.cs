using Cheddar.Core.Display;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// Runs the battery widgets (<see cref="TaskbarBadges"/>) on a thread of their own. Call it from the UI thread; its
/// events are raised there too.
/// </summary>
/// <remarks>
/// The widgets are owned by the taskbar, a window of Explorer, and Windows joins the input queues of both threads:
/// after a click on a widget whose thread doesn't answer, the taskbar takes no more clicks either. Here that thread
/// does nothing else, and it never waits for the UI thread, so a busy Cheddar window can't block the taskbar.
/// </remarks>
internal sealed class WidgetThread : IDisposable
{
    private readonly Action<Action> _onUi;
    private readonly Thread _thread;
    /// <summary>Only to run code on the widgets' thread.</summary>
    private Control? _entry;
    private TaskbarBadges? _badges;

    /// <summary>A widget was clicked with this button.</summary>
    public event Action<MouseButtons>? Clicked;

    /// <summary>The user dragged the widget to another place.</summary>
    public event Action<WidgetSpot>? Moved;

    /// <param name="onUi">Queues an action on the UI thread without waiting for it.</param>
    public WidgetThread(Action<Action> onUi)
    {
        _onUi = onUi;
        using var ready = new ManualResetEventSlim();
        _thread = new Thread(() => Run(ready)) { IsBackground = true, Name = "Cheddar widget" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
        ready.Wait();
    }

    private void Run(ManualResetEventSlim ready)
    {
        try
        {
            _entry = new Control();
            _ = _entry.Handle;
            _badges = new TaskbarBadges();
            _badges.Clicked += button => _onUi(() => Clicked?.Invoke(button));
            _badges.Moved += spot => _onUi(() => Moved?.Invoke(spot));
        }
        finally
        {
            ready.Set();
        }
        Application.Run();
        _badges.Dispose();
        _entry.Dispose();
    }

    /// <inheritdoc cref="TaskbarBadges.SetContent"/>
    public void SetContent(WidgetContent? content, string tooltip, bool allScreens, WidgetSpot spot) =>
        Post(() => _badges!.SetContent(content, tooltip, allScreens, spot));

    /// <inheritdoc cref="TaskbarBadges.Invalidate"/>
    public void Invalidate() => Post(() => _badges!.Invalidate());

    private void Post(Action action)
    {
        if (_thread.IsAlive) _entry?.BeginInvoke(action);
    }

    /// <summary>Removes the widgets. Short wait: the process ends anyway, and Windows removes what is left.</summary>
    public void Dispose()
    {
        Post(Application.ExitThread);
        _thread.Join(TimeSpan.FromSeconds(2));
    }
}
