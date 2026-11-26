using Godot;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Assets;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.ECS;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public sealed class PickleKnightEffects : CharacterEffects {
  private EffectPool<SprintSkillEffect> _dashPool;
  private EffectPool<SheenSkillEffect> _sheenPool;
  private EffectPool<HealingSkillEffect> _refreshPool;
  private EffectPool<HealingSkillEffect> _exploosionPool;

  protected override void Setup() {
    _dashPool = CreateSprintPool(SkillEffectCatalog.PickleKnightSlipNSlideScenePath);
    _sheenPool = CreateSheenPool(SkillEffectCatalog.PickleKnightDoubleDipScenePath);
    _refreshPool = CreateHealingPool(SkillEffectCatalog.PickleKnightRefreshScenePath);
    _exploosionPool = CreateHealingPool(SkillEffectCatalog.PickleKnightExploosionScenePath);
  }

  protected override void HandleCast(SkillCastEvent evt) {
    if (_layer == null || (evt.SkillAssetId != AssetIds.SkillPickleKnightPrimary &&
                           evt.SkillAssetId != AssetIds.SkillPickleKnightSecondary &&
                           evt.SkillAssetId != AssetIds.SkillPickleKnightTertiary &&
                           evt.SkillAssetId != AssetIds.SkillPickleKnightUltimate)) return;
    var frame = _engine?.PredictedFrame.Frame;
    if (frame == null || !frame.AssetRegistry.TryGet<SkillAsset>(evt.SkillAssetId, out var skill)) return;

    if (evt.SkillAssetId == AssetIds.SkillPickleKnightPrimary) {
      if (!UnitLookup.TryGetEntityByUnitId(ref frame, evt.UnitId, out var caster) ||
          !frame.Has<Stats>(caster)) return;
      EntityViewNode casterView = null;
      _view?.ViewsByUnitId.TryGetValue(evt.UnitId, out casterView);
      var dash = _dashPool.Rent();
      dash.Play(evt.Position.ToVector3(), Mathf.Max(frame.GetReadOnly<Stats>(caster).GameplayRadius.ToFloat(), 0.01f),
        casterView);
      return;
    }

    if (evt.SkillAssetId == AssetIds.SkillPickleKnightSecondary) {
      if (!UnitLookup.TryGetEntityByUnitId(ref frame, evt.UnitId, out var caster) ||
          !frame.Has<TransformComponent>(caster)) return;
      EntityViewNode casterView = null;
      _view?.ViewsByUnitId.TryGetValue(evt.UnitId, out casterView);
      var sheen = _sheenPool.Rent();
      sheen.Play(evt.Position.ToVector3(), frame.GetReadOnly<TransformComponent>(caster).Rotation.ToFloat(), casterView);
      return;
    }

    var refresh = evt.SkillAssetId == AssetIds.SkillPickleKnightTertiary;
    EntityViewNode follow = null;
    var radius = skill.AreaRadius.ToFloat();
    if (refresh) {
      if (!UnitLookup.TryGetEntityByUnitId(ref frame, evt.UnitId, out var caster) || !frame.Has<Stats>(caster))
        return;
      radius = frame.GetReadOnly<Stats>(caster).GameplayRadius.ToFloat();
      _view?.ViewsByUnitId.TryGetValue(evt.UnitId, out follow);
    }
    var pool = refresh ? _refreshPool : _exploosionPool;
    var effect = pool.Rent();
    effect.Play(evt.Position.ToVector3(), Mathf.Max(radius, 0.01f), follow);
  }
}
