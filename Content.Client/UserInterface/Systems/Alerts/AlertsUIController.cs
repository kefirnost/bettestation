using Content.Client.Alerts;
using Content.Client.Gameplay;
using Content.Client.UserInterface.Systems.Alerts.Widgets;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Shared.Alert;
using Robust.Client.GameObjects;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Prototypes;

namespace Content.Client.UserInterface.Systems.Alerts;

public sealed partial class AlertsUIController : UIController, IOnStateEntered<GameplayState>, IOnSystemChanged<ClientAlertsSystem>
{
    [Dependency] private IPlayerManager _player = default!;

    [UISystemDependency] private readonly ClientAlertsSystem? _alertsSystem = default;

    private IEnumerable<AlertsUI> GetAlertsUIs()
    {
        var screen = UIManager.ActiveScreen;
        if (screen is null)
            yield break;

        var vitals = screen.FindControl<AlertsUI>("VitalsAlerts");
        var statuses = screen.FindControl<AlertsUI>("StatusAlerts");

        if (vitals is not null || statuses is not null)
        {
            if (statuses is not null)
                yield return statuses;
            if (vitals is not null)
                yield return vitals;
            yield break;
        }

        if (UIManager.GetActiveUIWidgetOrNull<AlertsUI>() is { } alerts)
            yield return alerts;
    }

    public override void Initialize()
    {
        base.Initialize();

        var gameplayStateLoad = UIManager.GetUIController<GameplayStateLoadController>();
        gameplayStateLoad.OnScreenLoad += OnScreenLoad;
        gameplayStateLoad.OnScreenUnload += OnScreenUnload;
    }

    private void OnScreenUnload()
    {
        foreach (var widget in GetAlertsUIs())
            widget.AlertPressed -= OnAlertPressed;
    }

    private void OnScreenLoad()
    {
        foreach (var widget in GetAlertsUIs())
            widget.AlertPressed += OnAlertPressed;

        SyncAlerts();
    }

    private void OnAlertPressed(object? sender, ProtoId<AlertPrototype> e)
    {
        _alertsSystem?.AlertClicked(e);
    }

    private void SystemOnClearAlerts(object? sender, EventArgs e)
    {
        foreach (var widget in GetAlertsUIs())
            widget.ClearAllControls();
    }

    private void SystemOnSyncAlerts(object? sender, IReadOnlyDictionary<AlertKey, AlertState> e)
    {
        if (sender is not ClientAlertsSystem system)
            return;

        foreach (var widget in GetAlertsUIs())
            widget.SyncControls(system, system.AlertOrder, e);
    }

    public void OnSystemLoaded(ClientAlertsSystem system)
    {
        system.SyncAlerts += SystemOnSyncAlerts;
        system.ClearAlerts += SystemOnClearAlerts;
    }

    public void OnSystemUnloaded(ClientAlertsSystem system)
    {
        system.SyncAlerts -= SystemOnSyncAlerts;
        system.ClearAlerts -= SystemOnClearAlerts;
    }


    public void OnStateEntered(GameplayState state)
    {
        // initially populate the frame if system is available
        SyncAlerts();
    }

    public void SyncAlerts()
    {
        if (_alertsSystem?.ActiveAlerts is not { } alerts)
            return;

        foreach (var widget in GetAlertsUIs())
            widget.SyncControls(_alertsSystem, _alertsSystem.AlertOrder, alerts);
    }

    public void UpdateAlertSpriteEntity(EntityUid spriteViewEnt, AlertPrototype alert)
    {
        if (_player.LocalEntity is not { } player)
            return;

        if (!EntityManager.TryGetComponent<SpriteComponent>(spriteViewEnt, out var sprite))
            return;

        var ev = new UpdateAlertSpriteEvent((spriteViewEnt, sprite), player, alert);
        EntityManager.EventBus.RaiseLocalEvent(player, ref ev);
        EntityManager.EventBus.RaiseLocalEvent(spriteViewEnt, ref ev);
    }
}
