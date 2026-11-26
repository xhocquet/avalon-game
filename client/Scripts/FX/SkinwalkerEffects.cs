using Godot;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Assets;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public sealed class SkinwalkerEffects : CharacterEffects {
  private EffectPool<HealingSkillEffect> _pool;
  private EffectPool<SprintSkillEffect> _sprintPool;
  private EffectPool<SprintSkillEffect> _dashPool;

  protected override void Setup() {
    _pool = CreateHealingPool(SkillEffectCatalog.SkinwalkerEatToSurviveScenePath);
    _sprintPool = CreateSprintPool(SkillEffectCatalog.SkinwalkerSprintScenePath);
    _dashPool = CreateSprintPool(SkillEffectCatalog.SkinwalkerDailyPracticeScenePath);
  }

  protected override void HandleCast(SkillCastEvent evt) {
    if (_layer == null || (evt.SkillAssetId != AssetIds.SkillSkinwalkerPrimary &&
                           evt.SkillAssetId != AssetIds.SkillSkinwalkerSecondary &&
                           evt.SkillAssetId != AssetIds.SkillSkinwalkerTertiary)) return;
    var frame = _engine?.PredictedFrame.Frame;
    if (frame == null || !UnitLookup.TryGetEntityByUnitId(ref frame, evt.UnitId, out var caster) ||
        !frame.Has<Stats>(caster)) return;

    EntityViewNode follow = null;
    _view?.ViewsByUnitId.TryGetValue(evt.UnitId, out follow);
    var radius = Mathf.Max(frame.GetReadOnly<Stats>(caster).GameplayRadius.ToFloat(), 0.01f);
    if (evt.SkillAssetId == AssetIds.SkillSkinwalkerPrimary) {
      var sprint = _sprintPool.Rent();
      sprint.Play(evt.Position.ToVector3(), radius, follow);
      return;
    }
    if (evt.SkillAssetId == AssetIds.SkillSkinwalkerSecondary) {
      var dash = _dashPool.Rent();
      dash.Play(evt.Position.ToVector3(), radius, follow);
      return;
    }
    var effect = _pool.Rent();
    effect.Play(evt.Position.ToVector3(), radius, follow);
  }
}
