using Godot;
using Meesles.Avalon.Client.Scripts.GameState;
using Meesles.Avalon.Sim.Components;
using xpTURN.Klotho.Godot;

namespace Meesles.Avalon.Client.Scripts.View;

public partial class StructureTargetLine : MeshInstance3D {
  [Export] public Color IdleColor { get; set; } = new(0.55f, 0.55f, 0.55f, 0.25f);
  [Export] public float GroundHeight { get; set; } = 0.15f;

  private EntityViewNode _structure;
  private StandardMaterial3D _material;
  private int _lastCooldown;

  public override void _Ready() {
    _structure = GetParent() as EntityViewNode;
    ProcessPriority = 1001;
    _material = new StandardMaterial3D {
      ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
      Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
      AlbedoColor = IdleColor
    };
    MaterialOverride = _material;
    Visible = false;
  }

  public override void _Process(double delta) {
    Visible = false;
    var frame = _structure?.Engine?.PredictedFrame.Frame;
    if (frame == null || !_structure.IsVisibleInTree() ||
        !frame.Has<Combat>(_structure.EntityRef) ||
        !frame.Has<Health>(_structure.EntityRef) ||
        frame.GetReadOnly<Health>(_structure.EntityRef).Current <= 0) {
      _lastCooldown = 0;
      return;
    }

    ref readonly var combat = ref frame.GetReadOnly<Combat>(_structure.EntityRef);
    var fired = combat.CooldownRemainingTicks > _lastCooldown;
    _lastCooldown = combat.CooldownRemainingTicks;
    var targetId = combat.WindupTargetUnitId != 0 ? combat.WindupTargetUnitId : combat.TargetUnitId;
    if (_structure.GetParent() is not EntityViewUpdaterNode views || targetId == 0 ||
        !views.ViewsByUnitId.TryGetValue(targetId, out var target) ||
        !IsInstanceValid(target) || !target.IsVisibleInTree() ||
        !frame.Has<Health>(target.EntityRef) || frame.GetReadOnly<Health>(target.EntityRef).Current <= 0)
      return;

    var from = _structure.GlobalPosition + Vector3.Up * GroundHeight;
    var to = target.GlobalPosition + Vector3.Up * GroundHeight;
    var offset = to - from;
    if (offset.LengthSquared() < 0.0001f) return;
    GlobalTransform = new Transform3D(
      new Basis(new Quaternion(Vector3.Forward, offset.Normalized())) *
      Basis.FromScale(new Vector3(1, 1, offset.Length())), (from + to) * 0.5f);
    _material.AlbedoColor = IdleColor.Lerp(Colors.White,
      fired ? 1f : CombatView.CooldownProgress(frame, _structure.EntityRef));
    Visible = true;
  }
}
