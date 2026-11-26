using Godot;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Assets;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.ECS;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public sealed class CrystalGiantEffects : CharacterEffects {
  private EffectPool<SprintSkillEffect> _pool;
  private EffectPool<HitSparkSkillEffect> _punchPool;

  protected override void Setup() {
    _pool = CreateSprintPool(SkillEffectCatalog.CrystalGiantHardenScenePath);
    _punchPool = CreateHitSparkPool(SkillEffectCatalog.CrystalGiantSpikyPunchScenePath);
  }

  protected override void HandleCast(SkillCastEvent evt) {
    if (_layer == null || (evt.SkillAssetId != AssetIds.SkillCrystalGiantPrimary &&
                           evt.SkillAssetId != AssetIds.SkillCrystalGiantSecondary)) return;
    var frame = _engine?.PredictedFrame.Frame;
    if (frame == null || !UnitLookup.TryGetEntityByUnitId(ref frame, evt.UnitId, out var caster) ||
        !frame.Has<Stats>(caster)) return;

    EntityViewNode follow = null;
    _view?.ViewsByUnitId.TryGetValue(evt.UnitId, out follow);
    if (evt.SkillAssetId == AssetIds.SkillCrystalGiantPrimary) {
      if (!frame.Has<TransformComponent>(caster)) return;
      var punch = _punchPool.Rent();
      punch.Play(evt.Position.ToVector3(), frame.GetReadOnly<TransformComponent>(caster).Rotation.ToFloat(), follow);
      return;
    }
    var radius = Mathf.Max(frame.GetReadOnly<Stats>(caster).GameplayRadius.ToFloat(), 0.01f);
    var effect = _pool.Rent();
    effect.Play(evt.Position.ToVector3(), radius, follow);
  }
}
