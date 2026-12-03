using System.Collections.Generic;
using Godot;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.ECS;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client;

public sealed class MatchPlayersController {
  private readonly Control[] _slots;
  private readonly TextureRect[] _portraits;
  private readonly Label[] _unknown;
  private readonly StyleBoxFlat[] _borders;
  private readonly ProgressBar[] _healthBars;
  private readonly StyleBoxFlat[] _healthFills;
  private readonly Color[] _healthyColors;
  private readonly Label[] _respawnLabels;
  private readonly LastSeenPlayerState _state = new();
  private readonly HashSet<int> _onScreen = new();
  private Frame _frame;
  private int? _localPlayerId;
  private readonly Dictionary<int, Texture2D> _textures = new();
  private readonly List<PlayerFaction> _players = new(4);

  public MatchPlayersController(Control root) {
    _slots = [root.GetNode<Control>("LeftPlayerSlot"), root.GetNode<Control>("RightPlayerSlot"),
      root.GetNode<Control>("OuterLeftPlayerSlot"), root.GetNode<Control>("OuterRightPlayerSlot")];
    _portraits = new TextureRect[_slots.Length];
    _unknown = new Label[_slots.Length];
    _borders = new StyleBoxFlat[_slots.Length];
    _healthBars = new ProgressBar[_slots.Length];
    _healthFills = new StyleBoxFlat[_slots.Length];
    _healthyColors = new Color[_slots.Length];
    _respawnLabels = new Label[_slots.Length];
    for (var i = 0; i < _slots.Length; i++) {
      _portraits[i] = _slots[i].GetNode<TextureRect>("Portrait");
      _unknown[i] = _slots[i].GetNode<Label>("UnknownPlayer");
      _borders[i] = (StyleBoxFlat)_slots[i].GetThemeStylebox("panel").Duplicate();
      _slots[i].AddThemeStyleboxOverride("panel", _borders[i]);
      _healthBars[i] = _slots[i].GetNode<ProgressBar>("HealthBar");
      _healthFills[i] = (StyleBoxFlat)GD.Load<StyleBoxFlat>("res://Assets/UI/PortraitHealthFill.tres").Duplicate();
      _healthyColors[i] = _healthFills[i].BgColor;
      _healthBars[i].AddThemeStyleboxOverride("fill", _healthFills[i]);
      _respawnLabels[i] = _slots[i].GetNode<Label>("RespawnCountdown");
    }
    Clear();
    foreach (var faction in FactionCatalog.FactionDefs)
      _textures[faction.Id] = GD.Load<Texture2D>(faction.MinimapPortraitTexturePath);
  }

  public void Clear() {
    _frame = null;
    _localPlayerId = null;
    _state.Clear();
    _players.Clear();
    foreach (var label in _respawnLabels) label.Hide();
    foreach (var bar in _healthBars) {
      bar.Value = 0;
      bar.Hide();
    }
    foreach (var slot in _slots) {
      slot.Hide();
      slot.RemoveMeta("player_id");
    }
  }

  public void Sync(Frame frame, int? localPlayerId) {
    if (frame == null || localPlayerId == null ||
        !frame.TryGetSingleton<MatchSetupState>(out var setup) ||
        frame.GetReadOnly<MatchSetupState>(setup).TeamlessPruned == 0) return;

    _frame = frame;
    _localPlayerId = localPlayerId;

    _players.Clear();
    var filter = frame.Filter<PlayerFaction>();
    while (filter.Next(out var entity))
      _players.Add(frame.GetReadOnly<PlayerFaction>(entity));
    _players.Sort(static (a, b) => a.PlayerId.CompareTo(b.PlayerId));
    var localIndex = -1;
    for (var i = 0; i < _players.Count; i++)
      if (_players[i].PlayerId == localPlayerId.Value) {
        localIndex = i;
        break;
      }
    if (localIndex < 0) return;
    var local = _players[localIndex];
    _players.RemoveAt(localIndex);
    _players.Insert(0, local);

    for (var i = 0; i < _slots.Length; i++) {
      if (i >= _players.Count) {
        _slots[i].Hide();
        _slots[i].RemoveMeta("player_id");
        continue;
      }
      var player = _players[i];
      _borders[i].BorderColor = TeamPalette.Default.ForTeam(player.TeamId);
      var texture = _textures.GetValueOrDefault(player.FactionId);
      _portraits[i].Texture = texture;
      _unknown[i].Visible = texture == null;
      _slots[i].SetMeta("player_id", player.PlayerId);
      _slots[i].Show();
    }
  }

  public void SyncState(Camera3D camera, SceneTree tree, bool canObserveScreen) {
    if (_frame == null || _localPlayerId is not int localId) return;
    _onScreen.Clear();
    if (canObserveScreen && camera != null) {
      foreach (var node in tree.GetNodesInGroup("units")) {
        if (node is not EntityViewNode view || !view.IsVisibleInTree() ||
            !view.EntityRef.IsValid || !_frame.Entities.IsAlive(view.EntityRef) ||
            !_frame.Has<Hero>(view.EntityRef)) continue;
        var point = view.GlobalPosition + Vector3.Up;
        if (camera.IsPositionInFrustum(point))
          _onScreen.Add(_frame.GetReadOnly<Hero>(view.EntityRef).PlayerId);
      }
    }

    for (var i = 0; i < _slots.Length && i < _players.Count; i++) {
      var playerId = _players[i].PlayerId;
      _state.Observe(_frame, playerId, localId, _onScreen.Contains(playerId));
      var known = _state.TryGet(playerId, out var observation);
      var fraction = known ? observation.Fraction : 0;
      _healthBars[i].Value = fraction;
      _healthFills[i].BgColor = fraction < 0.2f ? TeamPalette.Default.TeamTwo : _healthyColors[i];
      _healthBars[i].Visible = known;
      var seconds = known ? observation.RespawnSeconds(_frame.Tick) : 0;
      _respawnLabels[i].Text = seconds > 0 ? seconds.ToString() : "";
      _respawnLabels[i].Visible = seconds > 0;
    }
  }
}
