using GdUnit4;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Assets;
using Meesles.Avalon.Sim.Components;
using Meesles.Avalon.Sim.Factories;
using xpTURN.Klotho.Core;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.ECS;
using static GdUnit4.Assertions;

namespace Meesles.Avalon.Client.Tests;

[TestSuite]
public class LastSeenPlayerStateTests {
  [TestCase(25, 81)]
  [TestCase(50, 41)]
  public void RespawnSecondsRoundUpUsingTheActualTickDuration(int deltaTimeMs, int remainingTicks) {
    var (frame, local, _) = CreateFrame(deltaTimeMs);
    frame.Add(local, new PendingRespawn { RemainingTicks = remainingTicks });
    var cache = new LastSeenPlayerState();
    cache.Observe(frame, 1, 1, false);
    AssertThat(cache.TryGet(1, out var observed)).IsTrue();
    AssertThat(observed.RespawnSeconds(frame.Tick)).IsEqual(3);
    AssertThat(observed.RespawnSeconds(frame.Tick + remainingTicks - 1)).IsEqual(1);
    AssertThat(observed.RespawnSeconds(frame.Tick + remainingTicks)).IsEqual(0);
  }

  [TestCase]
  public void HiddenEnemyDeathDoesNotRevealARespawnTimer() {
    var (frame, _, enemy) = CreateFrame();
    var cache = new LastSeenPlayerState();
    cache.Observe(frame, 2, 1, true);
    frame.Tick++;
    frame.Get<Health>(enemy).Current = FP64.Zero;
    frame.Add(enemy, new PendingRespawn { RemainingTicks = 400 });
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var hidden)).IsTrue();
    AssertThat(hidden.RespawnSeconds(frame.Tick)).IsEqual(0);
    AssertThat(hidden.Fraction).IsEqual(1f);
  }

  [TestCase]
  public void ObservedEnemyDeathNeverRevealsARespawnTimer() {
    var (frame, _, enemy) = CreateFrame();
    var cache = new LastSeenPlayerState();
    frame.Get<Health>(enemy).Current = FP64.Zero;
    frame.Add(enemy, new PendingRespawn { RemainingTicks = 400 });
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var initial)).IsTrue();
    AssertThat(initial.RespawnSeconds(frame.Tick)).IsEqual(0);
    frame.Tick += 40;
    frame.Get<PendingRespawn>(enemy).RemainingTicks = 800;
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var hidden)).IsTrue();
    AssertThat(hidden.RespawnSeconds(frame.Tick)).IsEqual(0);
    AssertThat(hidden.RespawnSeconds(400)).IsEqual(0);
    AssertThat(hidden.Fraction).IsEqual(0f);
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var seen)).IsTrue();
    AssertThat(seen.RespawnSeconds(frame.Tick)).IsEqual(0);
  }

  [TestCase]
  public void TeammateRespawnTimersStayLiveOffscreenAndClearOnRespawn() {
    var (frame, _, teammate) = CreateFrame();
    frame.Get<Team>(teammate).TeamId = 1;
    frame.Add(teammate, new PendingRespawn { RemainingTicks = 400 });
    var cache = new LastSeenPlayerState();
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var initial)).IsTrue();
    AssertThat(initial.RespawnSeconds(frame.Tick)).IsEqual(10);
    frame.Get<PendingRespawn>(teammate).RemainingTicks = 160;
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var refreshed)).IsTrue();
    AssertThat(refreshed.RespawnSeconds(frame.Tick)).IsEqual(4);
    frame.Remove<PendingRespawn>(teammate);
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var alive)).IsTrue();
    AssertThat(alive.RespawnSeconds(frame.Tick)).IsEqual(0);
  }

  [TestCase]
  public void TeammateHealthStaysLiveOffscreenIncludingDeathAndRespawn() {
    var (frame, _, teammate) = CreateFrame();
    frame.Get<Team>(teammate).TeamId = 1;
    frame.Get<TransformComponent>(teammate).Position = new FPVector3(FP64.FromInt(100), FP64.Zero, FP64.Zero);
    var cache = new LastSeenPlayerState();
    foreach (var health in new[] { 75, 0, 100 }) {
      frame.Tick++;
      frame.Get<Health>(teammate).Current = FP64.FromInt(health);
      cache.Observe(frame, 2, 1, false);
      AssertThat(cache.TryGet(2, out var observed)).IsTrue();
      AssertThat(observed.Current).IsEqual((float)health);
    }
    frame.Get<Stats>(teammate).Set(StatType.MaxHealth, FP64.FromInt(200));
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var increasedMax)).IsTrue();
    AssertThat(increasedMax.Fraction).IsEqual(0.5f);
  }

  [TestCase]
  public void StateVisibilityPolicySharesTeammatesButKeepsEnemiesObservationGated() {
    var (frame, _, other) = CreateFrame();
    AssertThat(PlayerStateVisibility.CanReadLive(frame, 1, other, false)).IsFalse();
    AssertThat(PlayerStateVisibility.CanReadLive(frame, 1, other, true)).IsTrue();
    frame.Get<Team>(other).TeamId = 1;
    AssertThat(PlayerStateVisibility.CanReadLive(frame, 1, other, false)).IsTrue();
    frame.Get<Team>(other).TeamId = 2;
    frame.Get<TransformComponent>(other).Position = new FPVector3(FP64.FromInt(100), FP64.Zero, FP64.Zero);
    AssertThat(PlayerStateVisibility.CanReadLive(frame, 1, other, true)).IsFalse();
  }

  [TestCase]
  public void UnseenEnemiesStayUnknownEvenWhenTheSimKnowsTheirHealth() {
    var (frame, _, enemy) = CreateFrame();
    var cache = new LastSeenPlayerState();
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out _)).IsFalse();
    frame.Get<TransformComponent>(enemy).Position = new FPVector3(FP64.FromInt(100), FP64.Zero, FP64.Zero);
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out _)).IsFalse();
  }

  [TestCase]
  public void OffscreenDamageAndMaxHealthChangesStayHiddenUntilSeenAgain() {
    var (frame, _, enemy) = CreateFrame();
    var cache = new LastSeenPlayerState();
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var initial)).IsTrue();
    AssertThat(initial.Fraction).IsEqual(1f);
    frame.Tick++;
    frame.Get<Health>(enemy).Current = FP64.FromInt(40);
    frame.Get<Stats>(enemy).Set(StatType.MaxHealth, FP64.FromInt(200));
    cache.Observe(frame, 2, 1, false);
    AssertThat(cache.TryGet(2, out var hidden)).IsTrue();
    AssertThat(hidden).IsEqual(initial);
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var seen)).IsTrue();
    AssertThat(seen.Fraction).IsEqual(0.2f);
  }

  [TestCase]
  public void FogHidesDeathAndRespawnEvenIfTheCameraStillCoversTheEnemy() {
    var (frame, _, enemy) = CreateFrame();
    var cache = new LastSeenPlayerState();
    frame.Get<Health>(enemy).Current = FP64.FromInt(60);
    cache.Observe(frame, 2, 1, true);
    frame.Get<TransformComponent>(enemy).Position = new FPVector3(FP64.FromInt(100), FP64.Zero, FP64.Zero);
    foreach (var health in new[] { 0, 100 }) {
      frame.Tick++;
      frame.Get<Health>(enemy).Current = FP64.FromInt(health);
      cache.Observe(frame, 2, 1, true);
      AssertThat(cache.TryGet(2, out var hidden)).IsTrue();
      AssertThat(hidden.Fraction).IsEqual(0.6f);
    }
    frame.Get<TransformComponent>(enemy).Position = new FPVector3(FP64.One, FP64.Zero, FP64.Zero);
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var visible)).IsTrue();
    AssertThat(visible.Fraction).IsEqual(1f);
  }

  [TestCase]
  public void LocalHealthIsLiveOffscreenAndResetRemovesEveryObservation() {
    var (frame, local, _) = CreateFrame();
    var cache = new LastSeenPlayerState();
    frame.Get<Health>(local).Current = FP64.FromInt(25);
    cache.Observe(frame, 1, 1, false);
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(1, out var own)).IsTrue();
    AssertThat(own.Fraction).IsEqual(0.25f);
    cache.Clear();
    AssertThat(cache.TryGet(1, out _)).IsFalse();
    AssertThat(cache.TryGet(2, out _)).IsFalse();
  }

  [TestCase]
  public void ObservedDeathIsZeroAndOlderFramesCannotOverwriteTheCache() {
    var (frame, _, enemy) = CreateFrame();
    var cache = new LastSeenPlayerState();
    frame.Tick = 20;
    frame.Get<Health>(enemy).Current = FP64.Zero;
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var dead)).IsTrue();
    AssertThat(dead.Fraction).IsEqual(0f);
    frame.Tick = 19;
    frame.Get<Health>(enemy).Current = FP64.FromInt(100);
    cache.Observe(frame, 2, 1, true);
    AssertThat(cache.TryGet(2, out var previous)).IsTrue();
    AssertThat(previous).IsEqual(dead);
  }

  private static (Frame Frame, EntityRef Local, EntityRef Enemy) CreateFrame(int deltaTimeMs = 25) {
    WarmupRegistry.RunAll();
    IDataAssetRegistryBuilder builder = new DataAssetRegistry();
    builder.RegisterRange(new IDataAsset[] { new VisionRulesAsset(AssetIds.VisionRules) });
    var simulation = new EcsSimulation(16, 2, deltaTimeMs: deltaTimeMs, assetRegistry: builder.Build());
    simulation.Initialize();
    var frame = simulation.Frame;
    var local = Spawn(frame, 1);
    var enemy = Spawn(frame, 2);
    return (frame, local, enemy);
  }

  private static EntityRef Spawn(Frame frame, int playerId) {
    var hero = frame.CreateEntity();
    frame.Add(hero, new Hero(playerId, 0));
    frame.Add(hero, new Team(playerId));
    frame.Add(hero, new UnitIdentity { UnitId = playerId, UnitTypeId = SimulationSetup.PlayerUnitTypeId });
    frame.Add(hero, TransformFactory.At(new FPVector3(FP64.FromInt(playerId), FP64.Zero, FP64.Zero)));
    frame.Add(hero, new Health(FP64.FromInt(100)));
    frame.Add(hero, Stats.Create().With(StatType.MaxHealth, FP64.FromInt(100)));
    return hero;
  }
}
