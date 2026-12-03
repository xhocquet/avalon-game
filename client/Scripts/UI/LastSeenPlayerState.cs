using System;
using System.Collections.Generic;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.ECS;

namespace Meesles.Avalon.Client;

public sealed class LastSeenPlayerState {
  private readonly Dictionary<int, Observation> _players = new();

  public readonly record struct Observation(float Current, float Maximum, int Tick, int RespawnTicks, int DeltaTimeMs) {
    public float Fraction => Maximum > 0 ? Math.Clamp(Current / Maximum, 0f, 1f) : 0f;

    public int RespawnSeconds(int currentTick) {
      var remaining = Math.Max(0, RespawnTicks - Math.Max(0, currentTick - Tick));
      return (int)Math.Ceiling(remaining * (double)DeltaTimeMs / 1000.0);
    }
  }

  public void Clear() => _players.Clear();

  public bool TryGet(int playerId, out Observation observation) => _players.TryGetValue(playerId, out observation);

  public void Observe(Frame frame, int playerId, int localPlayerId, bool onScreen) {
    if (frame == null || !UnitLookup.TryGetPlayerHero(ref frame, playerId, out var hero)) return;
    if (!PlayerStateVisibility.CanReadLive(frame, localPlayerId, hero, onScreen)) return;
    if (_players.TryGetValue(playerId, out var previous) && frame.Tick < previous.Tick) return;
    if (!frame.Has<Health>(hero) || !frame.Has<Stats>(hero)) return;

    var health = frame.GetReadOnly<Health>(hero).Current.ToFloat();
    var maximum = frame.GetReadOnly<Stats>(hero).MaxHealth.ToFloat();
    var respawnTicks = PlayerStateVisibility.CanReadLive(frame, localPlayerId, hero, false) && frame.Has<PendingRespawn>(hero)
      ? frame.GetReadOnly<PendingRespawn>(hero).RemainingTicks : 0;
    _players[playerId] = new Observation(health, maximum, frame.Tick, respawnTicks, TickMath.DeltaTimeMs(ref frame));
  }
}
