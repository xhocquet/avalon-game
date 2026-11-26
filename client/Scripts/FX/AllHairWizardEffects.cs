using Godot;
using Meesles.Avalon.Sim;
using Meesles.Avalon.Sim.Assets;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.Deterministic.Math;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public sealed class AllHairWizardEffects : CharacterEffects {
  private EffectPool<SprintSkillEffect> _pool;

  protected override void Setup() {
    _pool = CreateSprintPool(SkillEffectCatalog.AllHairWizardCloseShaveScenePath);
  }

  protected override void HandleCast(SkillCastEvent evt) {
    if (_layer == null || evt.SkillAssetId != AssetIds.SkillHairyWizardTertiary) return;
    var frame = _engine?.PredictedFrame.Frame;
    if (frame == null || !UnitLookup.TryGetEntityByUnitId(ref frame, evt.UnitId, out var caster) ||
        !frame.Has<Stats>(caster)) return;

    EntityViewNode follow = null;
    _view?.ViewsByUnitId.TryGetValue(evt.UnitId, out follow);
    var radius = Mathf.Max(frame.GetReadOnly<Stats>(caster).GameplayRadius.ToFloat(), 0.01f);
    var effect = _pool.Rent();
    effect.Play(evt.Position.ToVector3(), radius, follow);
  }
}
